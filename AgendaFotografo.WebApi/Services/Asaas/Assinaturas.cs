using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.CrossCutting.Services.Asaas.Models;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Assinatura;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Services.Emails;
using AgendaFotografo.WebApi.Validators.Assinatura;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>
/// Assinatura pelo Checkout do Asaas (planos 33 e 34). Antes de qualquer decisão, consulta as assinaturas no Asaas, dentro da trava da
/// conta. Regras que não podem ser afrouxadas: na dúvida nada é criado nem cancelado; há no máximo um Checkout aberto por conta, e o novo só
/// nasce com o anterior comprovadamente fechado; o link só sai depois de gravado; <b>nenhuma transação do banco fica aberta durante chamada ao
/// Asaas</b>. "Vigente" (Ativa ou Atrasada) quer dizer que a assinatura existe no Asaas; se foi paga, quem diz é o cálculo das cobranças.
/// <para>
/// Os métodos só lançam <see cref="Exception"/> (tipo exato) com o texto pronto para a tela, e o cancelamento da requisição. Log só com
/// <c>AssinanteId</c>, operação, tipo do erro, código HTTP e quantidades: nunca link, nome, documento, telefone, CEP, endereço, valor ou corpo,
/// e nunca a exceção (a mensagem dela pode trazer esses dados).
/// </para>
/// </summary>
public class Assinaturas(
    EfDbContext db,
    IUnitOfWork unitOfWork,
    AsaasClientes asaasClientes,
    AsaasClient asaasClient,
    AsaasSettings settings,
    AsaasTravas travas,
    EmailModelos emailModelos,
    AcessoContaCache acessoCache,
    ILogger<Assinaturas> logger)
{
    public const decimal ValorMinimo = 5m;

    public const string MsgSemPrazo = "Sua conta está liberada sem cobrança.";
    public const string MsgPlanoSemAssinatura = "A assinatura deste plano não está disponível.";
    public const string MsgJaTemAssinatura = "Sua conta já tem uma assinatura.";
    public const string MsgPendencia = "Encontramos uma pendência na sua assinatura. Fale com o suporte.";
    public const string MsgEmAndamento = "Há um pagamento em andamento. Aguarde alguns minutos e confira de novo.";
    public const string MsgCheckoutRecusado = "O Asaas não aceitou os dados. Confira telefone, CEP e endereço e tente de novo.";
    public const string MsgFalha = "Não foi possível abrir o pagamento agora. Tente de novo em alguns minutos.";

    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(AsaasCheckoutDados.MinutosParaExpirar);
    private static readonly TimeSpan MargemParaReaproveitar = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MargemParaDarPorFechado = TimeSpan.FromMinutes(10);

    /// <summary>Relógio local (a data de hoje, a validade do Checkout).</summary>
    public TimeProvider Relogio { get; init; } = TimeProvider.System;

    /// <summary>Prazo total de tudo o que vem antes de criar o Checkout; estourou, não cria (o Nginx corta em 120 s).</summary>
    public TimeSpan PrazoAntesDeCriar { get; init; } = TimeSpan.FromSeconds(90);

    /// <summary>Por que a consulta em andamento falhou, para quem não pode depender do texto do erro (o serviço é por escopo).</summary>
    private ResultadoConferencia _motivo;

    private sealed record Conta(
        Guid? PlanoId, string PlanoNome, decimal PlanoValor, RecorrenciaPlano Recorrencia, DateOnly? TesteAte, string? Telefone,
        string? Cliente, int? Ambiente);

    private DateTime Agora => Relogio.GetLocalNow().DateTime;

    /// <summary>
    /// Motivo pelo qual o plano e a conta não podem assinar; nulo se podem. Vale também para a <c>Situacao</c>.
    /// </summary>
    public static string? MotivoIndisponivel(decimal planoValor, RecorrenciaPlano recorrencia, DateOnly? testeAte)
        => MotivoDoPlano(planoValor, recorrencia) ?? (testeAte is null ? MsgSemPrazo : null);

    /// <summary>
    /// Só a parte do plano do <see cref="MotivoIndisponivel"/>: nulo se o plano pode ser assinado. Também usada pelo <c>AcessoConta</c>
    /// (plano 35): plano que não pode ser assinado não bloqueia.
    /// </summary>
    public static string? MotivoDoPlano(decimal planoValor, RecorrenciaPlano recorrencia)
        => planoValor <= 0 ? AsaasClientes.MsgSemCobranca
            : planoValor < ValorMinimo || recorrencia != RecorrenciaPlano.Mensal ? MsgPlanoSemAssinatura
            : null;

    /// <summary>
    /// O Checkout aberto serve de novo: mesmo plano, valor, primeira cobrança, cliente e ambiente, e mais de 5 minutos de validade. Só com
    /// o banco (vale para o <c>PrecisaEndereco</c>).
    /// </summary>
    public static bool PodeReaproveitar(Assinatura linha, Guid planoId, decimal valor, DateOnly primeiraCobranca, string? cliente,
        int ambiente, DateTime agora)
        => linha.ASN_STATUS == StatusAssinatura.Aguardando
            && !string.IsNullOrEmpty(linha.ASN_CHECKOUT_LINK)
            && linha.ASN_PLANO_ID == planoId
            && linha.ASN_VALOR == valor
            && linha.ASN_PRIMEIRA_COBRANCA == primeiraCobranca
            && linha.ASN_CLIENTE == cliente
            && linha.ASN_AMBIENTE == ambiente
            && linha.ASN_CHECKOUT_VALIDADE - agora > MargemParaReaproveitar;

    /// <summary>
    /// Situação para a tela "Minha assinatura": só o banco, sem chamar o Asaas. Com assinatura vigente, o plano, o valor e a data são os
    /// contratados, e ela aparece mesmo que o plano atual não seja mais assinável. Nenhum código do Asaas sai.
    /// </summary>
    public async Task<SituacaoAssinaturaResponse> ObterSituacaoAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        var ambiente = (int?)settings.Ambiente;
        var conta = await db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => new
            {
                a.ASS_CPF_CNPJ,
                a.ASS_TELEFONE,
                a.ASS_PLANO_ID,
                PlanoNome = a.Plano != null ? a.Plano.PLA_NOME : null,
                PlanoValor = a.Plano != null ? a.Plano.PLA_VALOR : 0m,
                Recorrencia = a.Plano != null ? a.Plano.PLA_RECORRENCIA : RecorrenciaPlano.Mensal,
                a.ASS_TESTE_ATE,
                a.ASS_ASAAS_CLIENTE,
                a.ASS_ASAAS_AMBIENTE
            })
            .FirstAsync(cancellationToken);

        var linhas = ambiente is null
            ? []
            : await db.Assinaturas.AsNoTracking().Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == ambiente)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync(cancellationToken);

        var linha = AssinaturaExibicao.LinhaAtual(linhas);
        var vigente = linha is not null && Assinatura.EhVigente(linha.ASN_STATUS) ? linha : null;
        var primeiraCobranca = TesteGratis.PrimeiraCobranca(conta.ASS_TESTE_ATE, DateOnly.FromDateTime(Agora));

        var mensagem = ambiente is null ? AsaasClientes.MsgIndisponivel
            : vigente is not null ? null
            : MotivoIndisponivel(conta.PlanoValor, conta.Recorrencia, conta.ASS_TESTE_ATE);

        var reaproveita = Aguardando(linhas) is { } aberta && ambiente is { } amb && conta.ASS_PLANO_ID is { } planoId
            && primeiraCobranca is { } data
            && PodeReaproveitar(aberta, planoId, conta.PlanoValor, data,
                conta.ASS_ASAAS_AMBIENTE == amb ? conta.ASS_ASAAS_CLIENTE : null, amb, Agora);

        var cobranca = vigente?.ASN_PRIMEIRA_COBRANCA ?? primeiraCobranca;
        return new SituacaoAssinaturaResponse
        {
            Disponivel = mensagem is null,
            Mensagem = mensagem,
            PlanoNome = vigente is null
                ? conta.PlanoNome
                : await db.Planos.AsNoTracking().Where(p => p.Id == vigente.ASN_PLANO_ID).Select(p => p.PLA_NOME)
                    .FirstOrDefaultAsync(cancellationToken),
            PlanoValor = vigente?.ASN_VALOR ?? conta.PlanoValor,
            PrecisaDocumento = string.IsNullOrWhiteSpace(conta.ASS_CPF_CNPJ),
            PrecisaTelefone = AsaasClientes.TelefoneComDdd(conta.ASS_TELEFONE) is null,
            PrecisaEndereco = !reaproveita,
            Status = linha?.ASN_STATUS,
            PrimeiraCobranca = cobranca,
            CobrancaHoje = cobranca == DateOnly.FromDateTime(Agora),
            Pagamento = AssinaturaExibicao.Pagamento(linha, DateOnly.FromDateTime(Agora)),
            PagoAte = linha?.ASN_PAGO_ATE
        };
    }

    /// <summary>Devolve o link de pagamento: o do Checkout aberto, se ainda serve, ou o de um novo, já gravado.</summary>
    public async Task<string> AssinarAsync(Guid assinanteId, AssinarModel model, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            return await ProtegerAsync(assinanteId, "Assinar", cancellationToken,
                () => AssinarNaTravaAsync(assinanteId, model, (int)ambiente, prazo.Token, comAba.Token));
        }
        finally
        {
            // Depois das gravações (mesmo com falha no meio: o que foi gravado já vale)
            acessoCache.Invalidar(assinanteId);
        }
    }

    /// <summary>
    /// Confere no Asaas e atualiza a linha (volta do pagamento ou botão). Usa o cliente já gravado: nunca cria nem altera nada no Asaas, e
    /// só cancela o Checkout que sobrou de uma conta já com assinatura. Lança se a consulta das assinaturas falhar, se houver pendência ou se
    /// existir assinatura sem linha no banco. Falha só nas cobranças (plano 34) vai ao log e não vira erro.
    /// </summary>
    public async Task ConferirAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            await ProtegerAsync(assinanteId, "Conferir", cancellationToken, async () =>
            {
                using var trava = await EntrarNaTravaAsync(assinanteId, comAba.Token);
                var (_, semLinha) = await ConferirNaTravaAsync(assinanteId, (int)ambiente, cancellationToken, comAba.Token);
                if (semLinha) throw new Exception(MsgJaTemAssinatura);
                return true;
            });
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    /// <summary>
    /// Confere uma conta em segundo plano (avisos e conferência diária, plano 34): o mesmo trabalho do <see cref="ConferirAsync"/>, mas
    /// devolvendo como terminou. Só lança o cancelamento pedido por quem chamou.
    /// </summary>
    public async Task<ResultadoConferencia> AtualizarPagamentoAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) return ResultadoConferencia.Falha;

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        _motivo = ResultadoConferencia.Falha;
        try
        {
            using var trava = await travas.EntrarAsync(assinanteId, limite.Token);
            if (trava is null) return ResultadoConferencia.Ocupada;

            var (resultado, semLinha) = await ConferirNaTravaAsync(assinanteId, (int)ambiente, cancellationToken, limite.Token);
            return semLinha ? ResultadoConferencia.Pendencia : resultado;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Os erros previstos (tipo exato Exception) já foram logados por quem os lançou
            if (ex.GetType() != typeof(Exception))
                logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                    assinanteId, "AtualizarPagamento", ex.GetType().Name);
            return _motivo;
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    /// <summary>
    /// Assinaturas e depois cobranças, já dentro da trava. Marca a próxima conferência (24 h; 1 h se falhar ou houver pendência) e, só se
    /// tudo terminou bem (cobranças inclusive), a <c>ASN_CONFERIDA_EM</c> (plano 35).
    /// <c>SemLinha</c>: há assinatura no Asaas que o banco não conhece.
    /// </summary>
    private async Task<(ResultadoConferencia Resultado, bool SemLinha)> ConferirNaTravaAsync(Guid assinanteId, int ambiente,
        CancellationToken requisicao, CancellationToken limite)
    {
        try
        {
            var conta = await LerContaAsync(assinanteId, limite);
            var linhas = await LerLinhasAsync(assinanteId, ambiente, limite);
            var cliente = conta.Ambiente == ambiente ? conta.Cliente : null;

            var existe = await ConsultarEAtualizarAsync(assinanteId, linhas, cliente, limite);
            var resultado = await CalcularPagamentoAsync(assinanteId, linhas, requisicao, limite);
            var semLinha = existe && !linhas.Any(l => Assinatura.EhVigente(l.ASN_STATUS));

            await MarcarConferenciaAsync(assinanteId, ambiente, resultado == ResultadoConferencia.Atualizada && !semLinha);
            return (resultado, semLinha);
        }
        catch (Exception) when (!requisicao.IsCancellationRequested)
        {
            await MarcarConferenciaAsync(assinanteId, ambiente, sucesso: false);
            throw;
        }
    }

    /// <summary>
    /// "Pago até" e Ativa/Atrasada a partir das cobranças de cada linha com assinatura, inclusive Cancelada (que só atualiza o "pago até").
    /// Todas as consultas vêm antes de qualquer alteração: falha do Asaas não grava nada.
    /// </summary>
    private async Task<ResultadoConferencia> CalcularPagamentoAsync(Guid assinanteId, List<Assinatura> linhas,
        CancellationToken requisicao, CancellationToken limite)
    {
        var resultado = ResultadoConferencia.Atualizada;
        var calculos = new List<(Assinatura Linha, PagamentoCalculado Calculo)>();
        try
        {
            foreach (var linha in linhas.Where(l => !string.IsNullOrEmpty(l.ASN_CODIGO)))
            {
                var cobrancas = await asaasClient.ListarCobrancasAsync(linha.ASN_CODIGO!, limite);
                var calculo = AsaasPagamentoCalculo.Calcular(cobrancas, linha.ASN_PRIMEIRA_COBRANCA.Day, linha.ASN_PAGO_ATE);
                if (calculo.Resultado == ResultadoConferencia.Atualizada)
                {
                    calculos.Add((linha, calculo));
                    continue;
                }

                resultado = calculo.Resultado;
                logger.LogWarning("Cobranças não aplicadas. AssinanteId={AssinanteId} Motivo={Motivo} Quantidade={Quantidade}",
                    assinanteId, calculo.Resultado, cobrancas.Count);
            }
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "ConsultarCobrancas", ex);
            return Classificar(ex.Tipo);
        }
        catch (OperationCanceledException) when (!requisicao.IsCancellationRequested)
        {
            return ResultadoConferencia.Falha;
        }

        foreach (var (linha, calculo) in calculos)
        {
            linha.ASN_PAGO_ATE = calculo.PagoAte;
            linha.ASN_ESTORNADA = calculo.PrimeiroDesfeito;
            if (Assinatura.EhVigente(linha.ASN_STATUS))
                linha.ASN_STATUS = calculo.Atrasada ? StatusAssinatura.Atrasada : StatusAssinatura.Ativa;
        }

        await GravarAsync();
        return resultado;
    }

    /// <summary>Direto no banco, sem o que estiver rastreado. Se falhar, só vai ao log: a conta continua vencida e é conferida de novo.</summary>
    private async Task MarcarConferenciaAsync(Guid assinanteId, int ambiente, bool sucesso)
    {
        var agora = Agora;
        DateTime? proxima = sucesso ? agora.AddHours(24) : agora.AddHours(1);
        DateTime? conferida = sucesso ? agora : null;
        try
        {
            // Sem sucesso, a última conferência boa fica como está
            await db.Assinaturas.Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == ambiente)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.ASN_PROXIMA_CONFERENCIA, proxima)
                    .SetProperty(l => l.ASN_CONFERIDA_EM, l => conferida ?? l.ASN_CONFERIDA_EM), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                assinanteId, "MarcarConferencia", ex.GetType().Name);
        }
    }

    private static ResultadoConferencia Classificar(AsaasTipoErro tipo) =>
        tipo is AsaasTipoErro.LimiteAtingido or AsaasTipoErro.ChaveRecusada or AsaasTipoErro.AcessoNegado
            ? ResultadoConferencia.LimiteOuChaveRecusada
            : ResultadoConferencia.Falha;

    private async Task<string> AssinarNaTravaAsync(Guid assinanteId, AssinarModel model, int ambiente, CancellationToken prazo,
        CancellationToken comAba)
    {
        using var trava = await EntrarNaTravaAsync(assinanteId, comAba);

        // 1. Regras do plano e da conta, e formato do que foi digitado: tudo antes de chamar o Asaas
        var conta = await LerContaAsync(assinanteId, comAba);
        var motivo = MotivoIndisponivel(conta.PlanoValor, conta.Recorrencia, conta.TesteAte);
        if (motivo is not null || conta.PlanoId is not { } planoId) throw new Exception(motivo ?? AsaasClientes.MsgSemCobranca);

        var urlSistema = emailModelos.UrlSistema;
        if (!Uri.TryCreate(urlSistema, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.IsLoopback)
        {
            logger.LogError("Assinatura indisponível: MailSettings:UrlSistema precisa ser https e não pode ser localhost (o Asaas recusa o retorno). AssinanteId={AssinanteId}",
                assinanteId);
            throw new Exception(MsgFalha);
        }

        var telefoneDaConta = AsaasClientes.TelefoneComDdd(conta.Telefone);
        var contato = MontarContato(model, telefoneDaConta is not null);
        var temContato = (telefoneDaConta ?? contato.Telefone) is not null && contato.Endereco is not null;

        // 2. Cliente no Asaas, com o documento, o telefone e o endereço. Aqui qualquer falha interrompe
        var cliente = await GarantirClienteAsync(assinanteId, model.ASS_CPF_CNPJ, contato, comAba);

        // 3. Assinaturas que já existem
        var linhas = await LerLinhasAsync(assinanteId, ambiente, comAba);
        if (await ConsultarEAtualizarAsync(assinanteId, linhas, cliente, comAba)) throw new Exception(MsgJaTemAssinatura);

        var primeiraCobranca = TesteGratis.PrimeiraCobranca(conta.TesteAte, DateOnly.FromDateTime(Agora))!.Value;

        // 4. Checkout em aberto: reaproveitar ou fechar
        var aguardando = Aguardando(linhas);
        if (aguardando is not null && EmAberto(aguardando))
        {
            if (PodeReaproveitar(aguardando, planoId, conta.PlanoValor, primeiraCobranca, cliente, ambiente, Agora))
                return aguardando.ASN_CHECKOUT_LINK!;

            if (!temContato) throw new Exception(AssinarValidator.MsgFaltaContato);
            await FecharAsync(assinanteId, linhas, aguardando, cliente, prazo, comAba);
        }

        // 5. Checkout novo, criado uma única vez
        if (!temContato) throw new Exception(AssinarValidator.MsgFaltaContato);

        var dados = AsaasCheckoutDados.Assinatura(cliente, assinanteId, conta.PlanoNome, conta.PlanoValor, primeiraCobranca, urlSistema);
        comAba.ThrowIfCancellationRequested();

        AsaasCheckout checkout;
        try
        {
            // Sem o cancelamento da requisição: fechar a aba não interrompe (o limite é o de 15 s do cliente)
            checkout = await asaasClient.CriarCheckoutAsync(dados, CancellationToken.None);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "CriarCheckout", ex);
            throw new Exception(ex.Tipo == AsaasTipoErro.RequisicaoInvalida ? MsgCheckoutRecusado : MsgFalha);
        }

        // A linha em aberto é reaproveitada; a que acabou de ser dada por usada não está mais aguardando
        var linha = Aguardando(linhas);
        if (linha is null)
        {
            linha = new Assinatura { ASN_ASSINANTE_ID = assinanteId };
            db.Assinaturas.Add(linha);
        }

        linha.ASN_PLANO_ID = planoId;
        linha.ASN_VALOR = conta.PlanoValor;
        linha.ASN_PRIMEIRA_COBRANCA = primeiraCobranca;
        linha.ASN_STATUS = StatusAssinatura.Aguardando;
        linha.ASN_AMBIENTE = ambiente;
        linha.ASN_CLIENTE = cliente;
        linha.ASN_CHECKOUT = checkout.Id!;
        linha.ASN_CHECKOUT_LINK = checkout.Link;
        linha.ASN_CHECKOUT_VALIDADE = Agora + Validade;
        linha.ASN_CODIGO = null;

        // Se não gravar, o link não sai e o Checkout expira sozinho
        await GravarAsync();
        return checkout.Link!;
    }

    /// <summary>
    /// Fecha o Checkout em aberto antes de criar outro. Cancelamento confirmado: apaga o link na hora. Sem confirmação (o Asaas dá o mesmo 400
    /// para "já pago" e "já cancelado"): consulta de novo; só segue se a consulta mostrar que o Checkout já foi usado.
    /// </summary>
    private async Task FecharAsync(Guid assinanteId, List<Assinatura> linhas, Assinatura aguardando, string cliente,
        CancellationToken prazo, CancellationToken comAba)
    {
        comAba.ThrowIfCancellationRequested();
        try
        {
            // Só o prazo: depois de pedido, o cancelamento não é largado porque a aba fechou
            await asaasClient.CancelarCheckoutAsync(aguardando.ASN_CHECKOUT, prazo);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "CancelarCheckout", ex);
            if (await ConsultarEAtualizarAsync(assinanteId, linhas, cliente, comAba)) throw new Exception(MsgJaTemAssinatura);
            if (aguardando.ASN_STATUS == StatusAssinatura.Aguardando) throw new Exception(MsgEmAndamento);
            return;
        }

        aguardando.ASN_CHECKOUT_LINK = null;
        await GravarAsync();
    }

    /// <summary>
    /// Consulta as assinaturas (lista do cliente atual e do cliente da linha em aberto, e pelo código a linha vigente que não veio) e atualiza
    /// as linhas. Devolve se existe assinatura ativa no Asaas. Qualquer consulta com falha interrompe sem gravar.
    /// </summary>
    private async Task<bool> ConsultarEAtualizarAsync(Guid assinanteId, List<Assinatura> linhas, string? cliente,
        CancellationToken cancellationToken)
    {
        var aguardando = Aguardando(linhas);
        var achadas = new Dictionary<string, AsaasAssinatura>(StringComparer.Ordinal);
        var naoEncontradas = 0;

        try
        {
            foreach (var codigo in new[] { cliente, aguardando?.ASN_CLIENTE }.Where(c => !string.IsNullOrEmpty(c)).Distinct())
                foreach (var assinatura in await asaasClient.ListarAssinaturasAsync(codigo!, cancellationToken))
                    achadas[assinatura.Id!] = assinatura;

            foreach (var linha in linhas.Where(l => Assinatura.EhVigente(l.ASN_STATUS)))
            {
                if (string.IsNullOrEmpty(linha.ASN_CODIGO))
                {
                    naoEncontradas++;
                    continue;
                }

                if (achadas.ContainsKey(linha.ASN_CODIGO)) continue;
                try
                {
                    achadas[linha.ASN_CODIGO] = await asaasClient.ObterAssinaturaAsync(linha.ASN_CODIGO, cancellationToken);
                }
                catch (AsaasException ex) when (ex.Tipo == AsaasTipoErro.NaoEncontrado)
                {
                    naoEncontradas++;
                }
            }
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "ConsultarAssinaturas", ex);
            _motivo = Classificar(ex.Tipo);
            throw new Exception(MsgFalha);
        }

        // Removida primeiro (ela volta como INACTIVE), depois o status
        var presentes = achadas.Values.Where(a => !a.Deleted).ToList();
        var ativas = presentes.Where(a => a.Status == "ACTIVE").ToList();
        var estranhas = presentes.Count(a => a.Status is not ("ACTIVE" or "EXPIRED"));
        if (ativas.Count > 1 || estranhas > 0 || naoEncontradas > 0)
        {
            logger.LogWarning(
                "Pendência na assinatura. AssinanteId={AssinanteId} Ativas={Ativas} OutroStatus={OutroStatus} NaoEncontradas={NaoEncontradas}",
                assinanteId, ativas.Count, estranhas, naoEncontradas);
            _motivo = ResultadoConferencia.Pendencia;
            throw new Exception(MsgPendencia);
        }

        // Assinatura que não veio do Checkout em aberto (ex.: criada à mão no painel): fecha o Checkout antes de aceitá-la, para ninguém pagar
        // os dois
        if (ativas.Count == 1 && aguardando is not null && aguardando.ASN_CHECKOUT != ativas[0].CheckoutSession
            && EmAberto(aguardando))
            await FecharSobrandoAsync(assinanteId, aguardando);

        var mudou = false;

        // Linha vigente cuja assinatura foi removida ou encerrada
        foreach (var linha in linhas.Where(l => Assinatura.EhVigente(l.ASN_STATUS)))
        {
            var assinatura = achadas[linha.ASN_CODIGO!];
            if (!assinatura.Deleted && assinatura.Status == "ACTIVE") continue;
            linha.ASN_STATUS = StatusAssinatura.Cancelada;
            mudou = true;
        }

        if (ativas.Count == 1)
        {
            var ativa = ativas[0];
            var linha = linhas.FirstOrDefault(l => l.ASN_CODIGO == ativa.Id)
                ?? linhas.FirstOrDefault(l => l.ASN_CHECKOUT == ativa.CheckoutSession)
                ?? Aguardando(linhas);

            // Sem linha: só recusa, não grava
            if (linha is not null && (!Assinatura.EhVigente(linha.ASN_STATUS) || linha.ASN_CODIGO != ativa.Id))
            {
                if (linha.ASN_CHECKOUT != ativa.CheckoutSession || linha.ASN_VALOR != ativa.Value)
                    logger.LogWarning("Assinatura com checkout ou valor diferente do gravado. AssinanteId={AssinanteId}", assinanteId);
                // Atrasada não volta a Ativa por aqui: quem decide é o cálculo das cobranças
                if (!Assinatura.EhVigente(linha.ASN_STATUS)) linha.ASN_STATUS = StatusAssinatura.Ativa;
                linha.ASN_CODIGO = ativa.Id;
                linha.ASN_CHECKOUT_LINK = null;
                mudou = true;
            }
        }
        else if (Aguardando(linhas) is { } aberta
            && achadas.Values.FirstOrDefault(a => a.CheckoutSession == aberta.ASN_CHECKOUT) is { } usada)
        {
            // Só sobraram removidas e encerradas: esse Checkout já foi usado
            aberta.ASN_STATUS = StatusAssinatura.Cancelada;
            aberta.ASN_CODIGO = usada.Id;
            aberta.ASN_CHECKOUT_LINK = null;
            mudou = true;
        }

        if (mudou) await GravarAsync();
        return ativas.Count == 1;
    }

    /// <summary>
    /// Fecha o Checkout que sobrou de uma conta já com assinatura. Sem confirmação, nada é gravado e a próxima conferência tenta de novo
    /// (passados 10 minutos da validade, ele é dado por fechado). Sem o cancelamento da requisição: o pedido feito precisa ser registrado.
    /// </summary>
    private async Task FecharSobrandoAsync(Guid assinanteId, Assinatura aguardando)
    {
        try
        {
            await asaasClient.CancelarCheckoutAsync(aguardando.ASN_CHECKOUT, CancellationToken.None);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "CancelarCheckoutSobrando", ex);
            _motivo = Classificar(ex.Tipo);
            throw new Exception(MsgEmAndamento);
        }

        aguardando.ASN_CHECKOUT_LINK = null;
        await GravarAsync();
    }

    private async Task<string> GarantirClienteAsync(Guid assinanteId, string? documento, ContatoAsaas contato,
        CancellationToken cancellationToken)
    {
        try
        {
            return await asaasClientes.GarantirDentroDaTravaAsync(assinanteId, documento, contato, cancellationToken);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "PrepararCliente", ex);
            // 400: a description do Asaas diz qual dado do cliente foi recusado
            throw new Exception(ex.Tipo == AsaasTipoErro.RequisicaoInvalida ? ex.Message : MsgFalha);
        }
        catch (Exception ex) when (ex.GetType() == typeof(Exception) && ex.Message == AsaasClientes.MsgFalha)
        {
            throw new Exception(MsgFalha);
        }
    }

    /// <summary>Confere o formato e normaliza. Com telefone na conta, o digitado é ignorado (nem é conferido).</summary>
    private static ContatoAsaas MontarContato(AssinarModel model, bool contaTemTelefone)
    {
        var conferido = new AssinarModel
        {
            Telefone = contaTemTelefone ? null : model.Telefone,
            Cep = model.Cep,
            Endereco = model.Endereco?.Trim(),
            Numero = model.Numero?.Trim(),
            Complemento = model.Complemento?.Trim(),
            Bairro = model.Bairro?.Trim()
        };
        var erro = ValidationHelper.ValidateModel(conferido, new AssinarValidator());
        if (erro is not null) throw new Exception(erro);

        return new ContatoAsaas
        {
            Telefone = AsaasClientes.TelefoneComDdd(conferido.Telefone),
            Endereco = !AssinarValidator.TemAlgumCampoDeEndereco(conferido)
                ? null
                : new EnderecoAsaas
                {
                    Cep = AssinanteCadastro.SomenteDigitosOuNulo(conferido.Cep)!,
                    Endereco = conferido.Endereco!,
                    Numero = conferido.Numero!,
                    Complemento = conferido.Complemento ?? string.Empty,
                    Bairro = conferido.Bairro!
                }
        };
    }

    private async Task<IDisposable> EntrarNaTravaAsync(Guid assinanteId, CancellationToken cancellationToken) =>
        await travas.EntrarAsync(assinanteId, cancellationToken) ?? throw new Exception(AsaasClientes.MsgEmPreparo);

    private async Task<Conta> LerContaAsync(Guid assinanteId, CancellationToken cancellationToken) =>
        await db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => new Conta(a.ASS_PLANO_ID, a.Plano != null ? a.Plano.PLA_NOME : string.Empty,
                a.Plano != null ? a.Plano.PLA_VALOR : 0m, a.Plano != null ? a.Plano.PLA_RECORRENCIA : RecorrenciaPlano.Mensal,
                a.ASS_TESTE_ATE, a.ASS_TELEFONE, a.ASS_ASAAS_CLIENTE, a.ASS_ASAAS_AMBIENTE))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new Exception(MsgFalha);

    /// <summary>Linhas da conta no ambiente em uso, rastreadas, da mais nova para a mais antiga.</summary>
    private async Task<List<Assinatura>> LerLinhasAsync(Guid assinanteId, int ambiente, CancellationToken cancellationToken) =>
        await db.Assinaturas.Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == ambiente)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(cancellationToken);

    private static Assinatura? Aguardando(List<Assinatura> linhas) =>
        linhas.FirstOrDefault(l => l.ASN_STATUS == StatusAssinatura.Aguardando);

    /// <summary>Pode ainda ser pago: tem link e não passaram 10 minutos da validade.</summary>
    private bool EmAberto(Assinatura linha) =>
        !string.IsNullOrEmpty(linha.ASN_CHECKOUT_LINK) && Agora <= linha.ASN_CHECKOUT_VALIDADE + MargemParaDarPorFechado;

    /// <summary>Sem o cancelamento da requisição: o que o Asaas já fez precisa ficar registrado.</summary>
    private Task GravarAsync() => unitOfWork.SaveChangesAsync(CancellationToken.None);

    /// <summary>
    /// Só <see cref="Exception"/> com texto pronto sai daqui (e o cancelamento da requisição). O resto (prazo estourado, banco, defeito) vira
    /// <see cref="MsgFalha"/>, com só o tipo no log: a mensagem de um erro do banco pode trazer os códigos.
    /// </summary>
    private async Task<T> ProtegerAsync<T>(Guid assinanteId, string operacao, CancellationToken requisicao, Func<Task<T>> acao)
    {
        try
        {
            return await acao();
        }
        catch (OperationCanceledException) when (requisicao.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex.GetType() != typeof(Exception))
        {
            logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                assinanteId, operacao, ex.GetType().Name);
            throw new Exception(MsgFalha);
        }
    }

    private void Registrar(Guid assinanteId, string operacao, AsaasException ex) =>
        logger.LogWarning("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Tipo={Tipo} Codigo={Codigo}",
            assinanteId, operacao, ex.Tipo, ex.CodigoHttp);
}
