using System.Globalization;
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
    public const string MsgContaBloqueada = "Sua conta está bloqueada. Fale com o suporte.";
    public const string MsgPlanoSemAssinatura = "A assinatura deste plano não está disponível.";
    public const string MsgJaTemAssinatura = "Sua conta já tem uma assinatura.";
    public const string MsgPendencia = "Encontramos uma pendência na sua assinatura. Fale com o suporte.";
    public const string MsgEmAndamento = "Há um pagamento em andamento. Aguarde alguns minutos e confira de novo.";
    public const string MsgCheckoutRecusado = "O Asaas não aceitou os dados. Confira telefone, CEP e endereço e tente de novo.";
    public const string MsgFalha = "Não foi possível abrir o pagamento agora. Tente de novo em alguns minutos.";
    public const string MsgSemConfirmacao = "Não conseguimos confirmar o cancelamento. Tente de novo em alguns minutos.";
    public const string MsgSemAssinatura = "Sua conta não tem uma assinatura ativa.";
    public const string MsgTrocaEmAtraso = "Há um pagamento em atraso. Pague a fatura antes de trocar o cartão.";
    public const string MsgTrocaEmConfirmacao = "Há um pagamento em confirmação. Tente trocar o cartão depois.";
    public const string MsgTrocaPerto = "A próxima cobrança é em {0}. Troque o cartão depois dela.";
    public const string MsgTrocaJaFeita = "Seu cartão já foi trocado.";
    public const string MsgSemFatura = "Não há fatura para pagar. Para voltar, assine de novo.";
    public const string MsgPagamentoConfirmado = "Seu pagamento já foi confirmado.";
    public const string MsgHaFatura = "Há uma fatura para pagar. Use Pagar fatura.";
    public const string MsgHistorico = "Não foi possível carregar os pagamentos agora. Tente de novo em alguns minutos.";

    // Textos para o Admin (plano 37)
    public const string MsgAdminTemAssinatura = "Esta conta tem uma assinatura ativa. Cancele a assinatura antes.";
    public const string MsgAdminEmAndamento = "Há um pagamento em andamento nesta conta. Aguarde alguns minutos e tente de novo.";
    public const string MsgAdminSemConferencia = "Não conseguimos conferir a assinatura no Asaas. Nada foi alterado.";
    public const string MsgAdminPendencia = "Há uma pendência no Asaas. Resolva no painel e clique em Conferir agora.";

    /// <summary>Dias mínimos até a próxima cobrança para trocar o cartão: dão tempo de repetir a remoção que falhar.</summary>
    public const int DiasParaTrocarCartao = 2;

    /// <summary>Máximo de cobranças no histórico.</summary>
    public const int LimiteHistorico = 24;

    private static readonly TimeSpan Validade = TimeSpan.FromMinutes(AsaasCheckoutDados.MinutosParaExpirar);
    private static readonly TimeSpan MargemParaReaproveitar = TimeSpan.FromMinutes(5);
    /// <summary>Tempo depois da validade em que o Checkout ainda é tratado como aberto.</summary>
    public static readonly TimeSpan MargemParaDarPorFechado = TimeSpan.FromMinutes(10);

    /// <summary>Relógio local (a data de hoje, a validade do Checkout).</summary>
    public TimeProvider Relogio { get; init; } = TimeProvider.System;

    /// <summary>Prazo total de tudo o que vem antes de criar o Checkout; estourou, não cria (o Nginx corta em 120 s).</summary>
    public TimeSpan PrazoAntesDeCriar { get; init; } = TimeSpan.FromSeconds(90);

    /// <summary>Por que a consulta em andamento falhou, para quem não pode depender do texto do erro (o serviço é por escopo).</summary>
    private ResultadoConferencia _motivo;

    private sealed record Conta(
        Guid? PlanoId, string PlanoNome, decimal PlanoValor, RecorrenciaPlano Recorrencia, DateOnly? TesteAte, string? Telefone,
        string? Cliente, int? Ambiente, bool Ativo);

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
        var pagoAte = MaiorPagoAte(linhas);
        var primeiraCobranca = TesteGratis.PrimeiraCobranca(conta.ASS_TESTE_ATE, DateOnly.FromDateTime(Agora), pagoAte);

        var mensagem = ambiente is null ? AsaasClientes.MsgIndisponivel
            : vigente is not null ? null
            : MotivoIndisponivel(conta.PlanoValor, conta.Recorrencia, conta.ASS_TESTE_ATE);

        var reaproveita = Aguardando(linhas) is { } aberta && ambiente is { } amb && conta.ASS_PLANO_ID is { } planoId
            && primeiraCobranca is { } data
            && PodeReaproveitar(aberta, planoId, conta.PlanoValor, data,
                conta.ASS_ASAAS_AMBIENTE == amb ? conta.ASS_ASAAS_CLIENTE : null, amb, Agora);

        var cobranca = vigente?.ASN_PRIMEIRA_COBRANCA ?? primeiraCobranca;
        var hoje = DateOnly.FromDateTime(Agora);
        var usaAte = pagoAte is null || conta.ASS_TESTE_ATE > pagoAte ? conta.ASS_TESTE_ATE : pagoAte;
        var proxima = vigente is { ASN_STATUS: StatusAssinatura.Ativa } ? ProximaCobranca(vigente) : (DateOnly?)null;
        // "Voltar a assinar": preço e data de agora, pela mesma regra do VoltarAAssinar
        var atrasada = vigente is { ASN_STATUS: StatusAssinatura.Atrasada };
        var voltar = atrasada && MotivoIndisponivel(conta.PlanoValor, conta.Recorrencia, conta.ASS_TESTE_ATE) is null;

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
            // Em atraso, voltar a assinar cria sempre um Checkout novo
            PrecisaEndereco = atrasada || !reaproveita,
            Status = linha?.ASN_STATUS,
            PrimeiraCobranca = cobranca,
            CobrancaHoje = cobranca == DateOnly.FromDateTime(Agora),
            Pagamento = AssinaturaExibicao.Pagamento(linha, hoje, pagoAte),
            // O maior da conta: não some quando a linha mostrada muda
            PagoAte = pagoAte,
            Cancelada = vigente is null && linhas.Any(l => l.ASN_STATUS == StatusAssinatura.Cancelada),
            // "Sem prazo" é liberada sem data: "usa até" contradiria o texto da tela
            UsaAte = conta.ASS_TESTE_ATE is not null && usaAte >= hoje ? usaAte : null,
            ProximaCobranca = proxima >= hoje ? proxima : null,
            PodeTrocarCartao = proxima >= hoje.AddDays(DiasParaTrocarCartao),
            PodePagarFatura = vigente is { ASN_STATUS: StatusAssinatura.Atrasada, ASN_ESTORNADA: false },
            TrocaEmAndamento = TrocaAberta(linhas) is not null,
            PlanoAtualNome = voltar ? conta.PlanoNome : null,
            PrecoAtual = voltar ? conta.PlanoValor : null,
            PrimeiraCobrancaAoVoltar = voltar ? primeiraCobranca : null,
            CobrancaHojeAoVoltar = voltar && primeiraCobranca == hoje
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
    /// Os textos deste serviço falam com a própria conta; para o Admin (plano 37) viram os dele. O que não está na lista (ex.: cancelamento
    /// sem confirmação, pagamento indisponível) sai como está.
    /// </summary>
    public static string TextoParaAdmin(string mensagem) => mensagem switch
    {
        MsgPendencia or MsgJaTemAssinatura => MsgAdminPendencia,
        MsgEmAndamento or AsaasClientes.MsgEmPreparo => MsgAdminEmAndamento,
        MsgFalha => MsgAdminSemConferencia,
        _ => mensagem
    };

    /// <summary>
    /// Para as ações do Admin que deixariam a conta sendo cobrada por engano (plano 37): confere que ela não tem assinatura, fecha o Checkout
    /// aberto e <b>entrega a trava da conta a quem chamou</b>, que a solta depois do commit (e antes de qualquer outra chamada que use a
    /// trava). Só chama o Asaas com linha vigente, Checkout aberto ou Checkout vencido ainda sem conferência boa depois do prazo dele. Recusa (com a trava já solta) se houver assinatura ou faltar prova.
    /// Chamar fora de transação. Com o pagamento desligado vale só o banco, no ambiente de produção.
    /// </summary>
    public async Task<IDisposable> TravarSemAssinaturaAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);

        IDisposable? trava = null;
        try
        {
            trava = await travas.EntrarAsync(assinanteId, cancellationToken) ?? throw new Exception(MsgAdminEmAndamento);

            var emUso = (int?)settings.Ambiente;
            var ambiente = emUso ?? (int)AmbienteAsaas.Producao;
            var linhas = await LerLinhasAsync(assinanteId, ambiente, comAba.Token);
            var temVigente = linhas.Any(l => Assinatura.EhVigente(l.ASN_STATUS));
            var temCheckout = Aguardando(linhas) is { } aberta && EmAberto(aberta);
            // Vencido, mas pode ter sido pago (aviso perdido): só uma consulta feita depois do prazo prova que não foi
            var semProva = emUso is not null && Aguardando(linhas) is { } vencida && !EmAberto(vencida) && SemConferenciaAposVencer(vencida);

            if (!temVigente && !temCheckout && !semProva) return trava;

            // Sem o pagamento configurado não há como conferir nem fechar nada
            if (emUso is null) throw new Exception(temVigente ? MsgAdminTemAssinatura : MsgAdminEmAndamento);

            try
            {
                await ProtegerAsync(assinanteId, "AcaoDoAdmin", cancellationToken, async () =>
                {
                    await FecharSemAssinaturaAsync(assinanteId, ambiente, prazo.Token, comAba.Token, cancellationToken);
                    return true;
                });
            }
            catch (Exception ex) when (ex.GetType() == typeof(Exception))
            {
                throw new Exception(ex.Message == MsgJaTemAssinatura ? MsgAdminTemAssinatura : TextoParaAdmin(ex.Message));
            }
            finally
            {
                acessoCache.Invalidar(assinanteId);
            }

            return trava;
        }
        catch
        {
            trava?.Dispose();
            throw;
        }
    }

    /// <summary>Já na trava: confere a conta no Asaas e, sem assinatura, fecha o Checkout que ainda poderia ser pago.</summary>
    /// <remarks>Basta a consulta das assinaturas, que lança se falhar ou houver pendência. As cobranças não contam: uma assinatura antiga
    /// cancelada com cobrança ilegível não pode travar a ação.</remarks>
    private async Task FecharSemAssinaturaAsync(Guid assinanteId, int ambiente, CancellationToken prazo, CancellationToken comAba,
        CancellationToken requisicao)
    {
        var (_, semLinha) = await ConferirNaTravaAsync(assinanteId, ambiente, requisicao, comAba);
        if (semLinha) throw new Exception(MsgPendencia);

        var linhas = await LerLinhasAsync(assinanteId, ambiente, comAba);
        if (linhas.Any(l => Assinatura.EhVigente(l.ASN_STATUS))) throw new Exception(MsgAdminTemAssinatura);

        if (Aguardando(linhas) is not { } aberta || !EmAberto(aberta)) return;
        var conta = await LerContaAsync(assinanteId, comAba);
        // Sem prova de que fechou, lança: se o Checkout foi pago no meio, a consulta mostra a assinatura
        await FecharAsync(assinanteId, linhas, aberta, conta.Ambiente == ambiente && conta.Cliente is not null
            ? conta.Cliente
            : aberta.ASN_CLIENTE, prazo, comAba);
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
    /// Cancela (plano 36): remove no Asaas as assinaturas ativas da conta (e fecha o Checkout de troca de cartão) e só grava Cancelada com a
    /// remoção confirmada por nova consulta. Sem nada ativo, grava o que viu e termina bem, então repetir não dá erro. Depois de pedida, a
    /// remoção não é interrompida pelo fechamento da aba.
    /// </summary>
    public async Task CancelarAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            await ProtegerAsync(assinanteId, "Cancelar", cancellationToken, async () =>
            {
                using var trava = await EntrarNaTravaAsync(assinanteId, comAba.Token);
                try
                {
                    await CancelarNaTravaAsync(assinanteId, (int)ambiente, prazo.Token, comAba.Token);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    await MarcarConferenciaAsync(assinanteId, (int)ambiente, sucesso: false);
                    throw;
                }

                return true;
            });
        }
        // O texto genérico fala em abrir o pagamento; aqui o que falta é a confirmação
        catch (Exception ex) when (ex.GetType() == typeof(Exception) && ex.Message == MsgFalha)
        {
            throw new Exception(MsgSemConfirmacao);
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    private async Task<ResultadoConferencia> CancelarNaTravaAsync(Guid assinanteId, int ambiente, CancellationToken prazo, CancellationToken comAba)
    {
        var conta = await LerContaAsync(assinanteId, comAba);
        var linhas = await LerLinhasAsync(assinanteId, ambiente, comAba);
        var cliente = conta.Ambiente == ambiente ? conta.Cliente : null;

        // Checkout de troca de cartão: a linha Aguardando ao lado de uma vigente
        var troca = linhas.Any(l => Assinatura.EhVigente(l.ASN_STATUS)) ? Aguardando(linhas) : null;

        var (achadas, naoEncontradas) = await LerAssinaturasAsync(assinanteId, linhas, cliente, comAba);
        var ativas = await AtivasDaContaAsync(assinanteId, linhas, achadas, naoEncontradas);

        // Troca ainda não paga: fechar o Checkout antes, para ela não virar assinatura depois do cancelamento
        if (troca is not null && !ativas.Any(a => a.CheckoutSession == troca.ASN_CHECKOUT))
        {
            var fechado = true;
            if (EmAberto(troca))
            {
                comAba.ThrowIfCancellationRequested();
                try
                {
                    await asaasClient.CancelarCheckoutAsync(troca.ASN_CHECKOUT, prazo);
                }
                catch (AsaasException ex)
                {
                    Registrar(assinanteId, "CancelarCheckoutDaTroca", ex);
                    (achadas, naoEncontradas) = await LerAssinaturasAsync(assinanteId, linhas, cliente, comAba);
                    ativas = await AtivasDaContaAsync(assinanteId, linhas, achadas, naoEncontradas);
                    // A prova de que fechou é uma assinatura nascida dele
                    if (!achadas.Values.Any(a => a.CheckoutSession == troca.ASN_CHECKOUT)) throw new Exception(MsgEmAndamento);
                    fechado = false;
                }
            }

            if (fechado)
            {
                troca.ASN_STATUS = StatusAssinatura.Cancelada;
                troca.ASN_CHECKOUT_LINK = null;
                await GravarAsync();
            }
        }

        if (ativas.Count > 0)
        {
            comAba.ThrowIfCancellationRequested();
            var semConfirmacao = await RemoverEConfirmarAsync(assinanteId, ativas);
            if (semConfirmacao > 0)
            {
                logger.LogWarning("Remoção sem confirmação. AssinanteId={AssinanteId} Quantidade={Quantidade}", assinanteId, semConfirmacao);
                throw new Exception(MsgSemConfirmacao);
            }
        }

        // Sem nenhuma ativa: as vigentes passam a Canceladas
        await AplicarAsync(assinanteId, linhas, achadas, naoEncontradas);

        // Falha nas cobranças não desfaz o cancelamento: o "pago até" anterior fica e a conferência volta em 1 hora
        var resultado = await CalcularPagamentoAsync(assinanteId, linhas, CancellationToken.None, prazo);
        await MarcarConferenciaAsync(assinanteId, ambiente, resultado == ResultadoConferencia.Atualizada);
        return resultado;
    }

    /// <summary>
    /// Ativas para cancelar. Só as que têm linha na conta (pelo código ou pelo Checkout): qualquer outra, status desconhecido ou assinatura
    /// sumida é pendência, e nada é removido.
    /// </summary>
    private async Task<List<AsaasAssinatura>> AtivasDaContaAsync(Guid assinanteId, List<Assinatura> linhas,
        Dictionary<string, AsaasAssinatura> achadas, int naoEncontradas)
    {
        var presentes = achadas.Values.Where(a => !a.Deleted).ToList();
        var ativas = presentes.Where(a => a.Status == "ACTIVE").ToList();
        var estranhas = presentes.Count(a => a.Status is not ("ACTIVE" or "EXPIRED"));
        var semLinha = ativas.Count(a => !linhas.Any(l => l.ASN_CODIGO == a.Id
            || (!string.IsNullOrEmpty(a.CheckoutSession) && l.ASN_CHECKOUT == a.CheckoutSession)));
        if (semLinha == 0 && estranhas == 0 && naoEncontradas == 0) return ativas;

        logger.LogWarning(
            "Pendência no cancelamento. AssinanteId={AssinanteId} SemLinha={SemLinha} OutroStatus={OutroStatus} NaoEncontradas={NaoEncontradas}",
            assinanteId, semLinha, estranhas, naoEncontradas);
        await GravarPendenciaAsync(assinanteId, TipoDaPendencia(presentes, naoEncontradas));
        throw new Exception(MsgPendencia);
    }

    /// <summary>
    /// Remove e confirma cada uma por nova consulta, inclusive depois de falha ou tempo esgotado. Devolve quantas ficaram sem <c>deleted</c>.
    /// Depois do primeiro pedido, sem cancelamento (cada chamada tem o limite de 15 s do cliente).
    /// </summary>
    private async Task<int> RemoverEConfirmarAsync(Guid assinanteId, IReadOnlyList<AsaasAssinatura> ativas)
    {
        var semConfirmacao = 0;
        foreach (var assinatura in ativas)
        {
            try
            {
                await asaasClient.RemoverAssinaturaAsync(assinatura.Id!, CancellationToken.None);
            }
            catch (AsaasException ex)
            {
                Registrar(assinanteId, "RemoverAssinatura", ex);
                _motivo = Classificar(ex.Tipo);
            }

            try
            {
                // Só o Deleted é copiado: o resto continua como veio da primeira consulta
                assinatura.Deleted = (await asaasClient.ObterAssinaturaAsync(assinatura.Id!, CancellationToken.None)).Deleted;
            }
            catch (AsaasException ex)
            {
                Registrar(assinanteId, "ConfirmarRemocao", ex);
                _motivo = Classificar(ex.Tipo);
            }

            if (!assinatura.Deleted) semConfirmacao++;
        }

        return semConfirmacao;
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
            if (semLinha) await GravarPendenciaAsync(assinanteId, PendenciaAssinatura.Desconhecida);

            // Com troca aberta, a conta volta logo depois de o Checkout deixar de valer
            var trocaAte = TrocaAberta(linhas) is { } troca ? troca.ASN_CHECKOUT_VALIDADE + MargemParaDarPorFechado : (DateTime?)null;
            await MarcarConferenciaAsync(assinanteId, ambiente, resultado == ResultadoConferencia.Atualizada && !semLinha, trocaAte);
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
                // Só a pendência é gravada: status desconhecido é falha, como a de rede
                if (calculo.Resultado == ResultadoConferencia.Pendencia)
                    await GravarPendenciaAsync(assinanteId, PendenciaAssinatura.SemCobrancas);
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
    private async Task MarcarConferenciaAsync(Guid assinanteId, int ambiente, bool sucesso, DateTime? trocaAte = null)
    {
        var agora = Agora;
        DateTime? proxima = !sucesso ? agora.AddHours(1) : trocaAte ?? agora.AddHours(24);
        DateTime? conferida = sucesso ? agora : null;
        try
        {
            // Sem sucesso, a última conferência boa e a pendência ficam como estão
            await db.Assinaturas.Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == ambiente)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.ASN_PROXIMA_CONFERENCIA, proxima)
                    .SetProperty(l => l.ASN_CONFERIDA_EM, l => conferida ?? l.ASN_CONFERIDA_EM)
                    .SetProperty(l => l.ASN_PENDENCIA, l => sucesso ? null : l.ASN_PENDENCIA), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                assinanteId, "MarcarConferencia", ex.GetType().Name);
        }
    }

    /// <summary>
    /// Grava (ou limpa) a pendência em todas as linhas da conta no ambiente em uso, na hora, sem depender de quem chamou (plano 37). Conta
    /// sem linha não tem onde gravar. Se falhar, só vai ao log.
    /// </summary>
    private async Task GravarPendenciaAsync(Guid assinanteId, PendenciaAssinatura? pendencia)
    {
        if (settings.Ambiente is not { } ambiente) return;
        try
        {
            await db.Assinaturas.Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == (int)ambiente)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.ASN_PENDENCIA, pendencia), CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                assinanteId, "GravarPendencia", ex.GetType().Name);
        }
    }

    /// <summary>O que mais pesa primeiro: cobrança em dobro, depois a assinatura sumida, a inativa e o resto.</summary>
    /// <param name="presentes">Assinaturas lidas do Asaas e não removidas.</param>
    private static PendenciaAssinatura TipoDaPendencia(IReadOnlyCollection<AsaasAssinatura> presentes, int naoEncontradas)
        => presentes.Count(a => a.Status == "ACTIVE") > 1 ? PendenciaAssinatura.DuasAssinaturas
            : naoEncontradas > 0 ? PendenciaAssinatura.NaoEncontrada
            : presentes.Any(a => a.Status == "INACTIVE") ? PendenciaAssinatura.Inativa
            : PendenciaAssinatura.Desconhecida;

    private static ResultadoConferencia Classificar(AsaasTipoErro tipo) =>
        tipo is AsaasTipoErro.LimiteAtingido or AsaasTipoErro.ChaveRecusada or AsaasTipoErro.AcessoNegado
            ? ResultadoConferencia.LimiteOuChaveRecusada
            : ResultadoConferencia.Falha;

    /// <summary>O que já foi conferido para assinar: dados da conta, plano, retorno, cliente no Asaas e se há telefone e endereço.</summary>
    private sealed record Preparo(Conta Conta, Guid PlanoId, string UrlSistema, string Cliente, bool TemContato);

    private async Task<string> AssinarNaTravaAsync(Guid assinanteId, AssinarModel model, int ambiente, CancellationToken prazo,
        CancellationToken comAba)
    {
        using var trava = await EntrarNaTravaAsync(assinanteId, comAba);

        var preparo = await PrepararAssinaturaAsync(assinanteId, model, comAba);

        // 3. Assinaturas que já existem
        var linhas = await LerLinhasAsync(assinanteId, ambiente, comAba);
        if (await ConsultarEAtualizarAsync(assinanteId, linhas, preparo.Cliente, comAba)) throw new Exception(MsgJaTemAssinatura);

        // Plano 36: a data considera o que já foi pago. Sem conseguir ler as cobranças, nada é criado
        var calculo = await CalcularPagamentoAsync(assinanteId, linhas, comAba, comAba);
        if (calculo != ResultadoConferencia.Atualizada)
            throw new Exception(calculo == ResultadoConferencia.Pendencia ? MsgPendencia : MsgFalha);

        // Assinaturas e cobranças consultadas sem problema: uma pendência antiga foi resolvida (plano 37)
        await GravarPendenciaAsync(assinanteId, null);

        return await AbrirCheckoutAsync(assinanteId, preparo, linhas, ambiente, prazo, comAba);
    }

    private async Task<Preparo> PrepararAssinaturaAsync(Guid assinanteId, AssinarModel model, CancellationToken comAba)
    {
        // 1. Regras do plano e da conta, e formato do que foi digitado: tudo antes de chamar o Asaas
        var conta = await LerContaAsync(assinanteId, comAba);
        // Relido já na trava: quem esperou o Admin bloquear não abre pagamento (a requisição já estava autenticada)
        if (!conta.Ativo) throw new Exception(MsgContaBloqueada);
        var motivo = MotivoIndisponivel(conta.PlanoValor, conta.Recorrencia, conta.TesteAte);
        if (motivo is not null || conta.PlanoId is not { } planoId) throw new Exception(motivo ?? AsaasClientes.MsgSemCobranca);

        var urlSistema = UrlDeRetorno(assinanteId);

        var telefoneDaConta = AsaasClientes.TelefoneComDdd(conta.Telefone);
        var contato = MontarContato(model, telefoneDaConta is not null);
        var temContato = (telefoneDaConta ?? contato.Telefone) is not null && contato.Endereco is not null;

        // 2. Cliente no Asaas, com o documento, o telefone e o endereço. Aqui qualquer falha interrompe
        var cliente = await GarantirClienteAsync(assinanteId, model.ASS_CPF_CNPJ, contato, comAba);
        return new Preparo(conta, planoId, urlSistema, cliente, temContato);
    }

    /// <summary>Passos finais de assinar, com a conta já conferida e sem assinatura ativa.</summary>
    private async Task<string> AbrirCheckoutAsync(Guid assinanteId, Preparo preparo, List<Assinatura> linhas, int ambiente,
        CancellationToken prazo, CancellationToken comAba)
    {
        var (conta, planoId, urlSistema, cliente, temContato) = preparo;
        var primeiraCobranca =
            TesteGratis.PrimeiraCobranca(conta.TesteAte, DateOnly.FromDateTime(Agora), MaiorPagoAte(linhas))!.Value;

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

        var linha = await CriarCheckoutAsync(assinanteId, linhas, planoId, conta.PlanoNome, conta.PlanoValor, primeiraCobranca, cliente,
            ambiente, urlSistema, comAba);
        return linha.ASN_CHECKOUT_LINK!;
    }

    /// <summary>
    /// "Voltar a assinar" (plano 36, Ajuste 1): para a assinatura em atraso sem fatura que possa ser paga. Numa só entrada na trava, faz as
    /// conferências do <see cref="AssinarAsync"/>, cancela como o <see cref="CancelarAsync"/> e abre o pagamento novo. Tudo o que pode
    /// recusar vem antes do cancelamento; se só o Checkout falhar, a conta fica Cancelada e assina normalmente.
    /// </summary>
    public async Task<string> VoltarAAssinarAsync(Guid assinanteId, AssinarModel model, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            return await ProtegerAsync(assinanteId, "VoltarAAssinar", cancellationToken, async () =>
            {
                using var trava = await EntrarNaTravaAsync(assinanteId, comAba.Token);

                var preparo = await PrepararAssinaturaAsync(assinanteId, model, comAba.Token);
                var linhas = await ConferirParaAgirAsync(assinanteId, (int)ambiente, comAba.Token);
                var vigente = linhas.FirstOrDefault(l => Assinatura.EhVigente(l.ASN_STATUS));
                if (vigente is not null)
                {
                    if (vigente.ASN_STATUS == StatusAssinatura.Ativa) throw new Exception(MsgPagamentoConfirmado);
                    var cobrancas = await ListarCobrancasAsync(assinanteId, vigente.ASN_CODIGO!, MsgFalha, comAba.Token);
                    // Pagamento em análise ainda pode ser aprovado: cancelar agora levaria a pagar duas vezes
                    if (cobrancas.Any(c => !c.Deleted && c.Status == "AWAITING_RISK_ANALYSIS")) throw new Exception(MsgEmAndamento);
                    // Primeiro pagamento desfeito não tem fatura a pagar
                    if (!vigente.ASN_ESTORNADA && FaturaPagavel(cobrancas, vigente) is not null) throw new Exception(MsgHaFatura);
                    // Depois de cancelar haverá um Checkout novo: o que falta para ele é recusado antes
                    if (!preparo.TemContato) throw new Exception(AssinarValidator.MsgFaltaContato);

                    var calculo = await CancelarParaVoltarAsync(assinanteId, (int)ambiente, prazo.Token, comAba.Token, cancellationToken);
                    // Como no Assinar: sem ler as cobranças, nada é criado (a conta já está Cancelada)
                    if (calculo != ResultadoConferencia.Atualizada)
                        throw new Exception(calculo == ResultadoConferencia.Pendencia ? MsgPendencia : MsgFalha);
                    linhas = await LerLinhasAsync(assinanteId, (int)ambiente, comAba.Token);
                }

                return await AbrirCheckoutAsync(assinanteId, preparo, linhas, (int)ambiente, prazo.Token, comAba.Token);
            });
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    /// <summary>O mesmo cancelamento do <see cref="CancelarAsync"/>, já dentro da trava: sem confirmação, nenhum pagamento é aberto.</summary>
    private async Task<ResultadoConferencia> CancelarParaVoltarAsync(Guid assinanteId, int ambiente, CancellationToken prazo, CancellationToken comAba,
        CancellationToken requisicao)
    {
        try
        {
            return await CancelarNaTravaAsync(assinanteId, ambiente, prazo, comAba);
        }
        catch (Exception ex) when (!requisicao.IsCancellationRequested)
        {
            await MarcarConferenciaAsync(assinanteId, ambiente, sucesso: false);
            if (ex.GetType() == typeof(Exception) && ex.Message != MsgFalha) throw;

            if (ex.GetType() != typeof(Exception))
                logger.LogError("Falha na assinatura. AssinanteId={AssinanteId} Operacao={Operacao} Excecao={Excecao}",
                    assinanteId, "CancelarParaVoltar", ex.GetType().Name);
            throw new Exception(MsgSemConfirmacao);
        }
    }

    private string UrlDeRetorno(Guid assinanteId)
    {
        var urlSistema = emailModelos.UrlSistema;
        if (Uri.TryCreate(urlSistema, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !uri.IsLoopback)
            return urlSistema;

        logger.LogError("Assinatura indisponível: MailSettings:UrlSistema precisa ser https e não pode ser localhost (o Asaas recusa o retorno). AssinanteId={AssinanteId}",
            assinanteId);
        throw new Exception(MsgFalha);
    }

    /// <summary>Cria o Checkout uma única vez e grava na linha Aguardando (nova, se não houver). O link só sai depois de gravado.</summary>
    private async Task<Assinatura> CriarCheckoutAsync(Guid assinanteId, List<Assinatura> linhas, Guid planoId, string planoNome,
        decimal valor, DateOnly primeiraCobranca, string cliente, int ambiente, string urlSistema, CancellationToken comAba)
    {
        var dados = AsaasCheckoutDados.Assinatura(cliente, assinanteId, planoNome, valor, primeiraCobranca, urlSistema);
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
        linha.ASN_VALOR = valor;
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
        return linha;
    }

    /// <summary>
    /// Troca de cartão (plano 36): um Checkout com o plano e o valor contratados e a primeira cobrança na data da próxima. A antiga só sai
    /// quando a conferência vê a nova ativa (<see cref="AplicarAsync"/>), então quem desiste não perde nada.
    /// </summary>
    public async Task<string> TrocarCartaoAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            return await ProtegerAsync(assinanteId, "TrocarCartao", cancellationToken, async () =>
            {
                using var trava = await EntrarNaTravaAsync(assinanteId, comAba.Token);
                return await TrocarNaTravaAsync(assinanteId, (int)ambiente, prazo.Token, comAba.Token);
            });
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    private async Task<string> TrocarNaTravaAsync(Guid assinanteId, int ambiente, CancellationToken prazo, CancellationToken comAba)
    {
        var urlSistema = UrlDeRetorno(assinanteId);
        var trocaAntes = TrocaAberta(await LerLinhasAsync(assinanteId, ambiente, comAba));

        var linhas = await ConferirParaAgirAsync(assinanteId, ambiente, comAba);
        // A troca que estava aberta já foi paga e acabou de ser concluída: não abre outra
        if (trocaAntes is not null && Assinatura.EhVigente(trocaAntes.ASN_STATUS)) throw new Exception(MsgTrocaJaFeita);

        var vigente = linhas.FirstOrDefault(l => Assinatura.EhVigente(l.ASN_STATUS)) ?? throw new Exception(MsgSemAssinatura);
        if (vigente.ASN_STATUS == StatusAssinatura.Atrasada) throw new Exception(MsgTrocaEmAtraso);

        var hoje = DateOnly.FromDateTime(Agora);
        var proxima = ProximaCobranca(vigente);
        if (proxima < hoje) throw new Exception(MsgTrocaEmConfirmacao);
        if (proxima < hoje.AddDays(DiasParaTrocarCartao))
            throw new Exception(string.Format(MsgTrocaPerto, proxima.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));

        var aberta = Aguardando(linhas);
        if (aberta is not null && EmAberto(aberta))
        {
            if (PodeReaproveitar(aberta, vigente.ASN_PLANO_ID, vigente.ASN_VALOR, proxima, vigente.ASN_CLIENTE, ambiente, Agora))
                return aberta.ASN_CHECKOUT_LINK!;

            await FecharTrocaAsync(assinanteId, linhas, aberta, vigente.ASN_CLIENTE, prazo, comAba);
        }

        var planoNome = await db.Planos.AsNoTracking().Where(p => p.Id == vigente.ASN_PLANO_ID).Select(p => p.PLA_NOME)
            .FirstOrDefaultAsync(comAba) ?? string.Empty;
        var linha = await CriarCheckoutAsync(assinanteId, linhas, vigente.ASN_PLANO_ID, planoNome, vigente.ASN_VALOR, proxima,
            vigente.ASN_CLIENTE, ambiente, urlSistema, comAba);
        await MarcarConferenciaAsync(assinanteId, ambiente, sucesso: true, linha.ASN_CHECKOUT_VALIDADE + MargemParaDarPorFechado);
        return linha.ASN_CHECKOUT_LINK!;
    }

    /// <summary>Como o <see cref="FecharAsync"/>, mas com uma assinatura vigente ao lado (que continua existindo).</summary>
    private async Task FecharTrocaAsync(Guid assinanteId, List<Assinatura> linhas, Assinatura aberta, string cliente,
        CancellationToken prazo, CancellationToken comAba)
    {
        comAba.ThrowIfCancellationRequested();
        try
        {
            await asaasClient.CancelarCheckoutAsync(aberta.ASN_CHECKOUT, prazo);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "CancelarCheckoutDaTroca", ex);
            await ConsultarEAtualizarAsync(assinanteId, linhas, cliente, comAba);
            if (Assinatura.EhVigente(aberta.ASN_STATUS)) throw new Exception(MsgTrocaJaFeita);
            if (aberta.ASN_STATUS == StatusAssinatura.Aguardando) throw new Exception(MsgEmAndamento);
            return;
        }

        aberta.ASN_CHECKOUT_LINK = null;
        await GravarAsync();
    }

    /// <summary>Confere a conta antes de agir (troca de cartão e fatura): sem as assinaturas e as cobranças em dia, nada é feito.</summary>
    private async Task<List<Assinatura>> ConferirParaAgirAsync(Guid assinanteId, int ambiente, CancellationToken comAba)
    {
        var (resultado, semLinha) = await ConferirNaTravaAsync(assinanteId, ambiente, comAba, comAba);
        if (semLinha) throw new Exception(MsgPendencia);
        if (resultado != ResultadoConferencia.Atualizada)
            throw new Exception(resultado == ResultadoConferencia.Pendencia ? MsgPendencia : MsgFalha);
        return await LerLinhasAsync(assinanteId, ambiente, comAba);
    }

    /// <summary>
    /// Link da fatura vencida mais recente da assinatura atrasada (plano 36). Vencida há 1 mês ou mais não serve: pagar não liberaria o acesso.
    /// </summary>
    public async Task<string> ObterFaturaAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            return await ProtegerAsync(assinanteId, "Fatura", cancellationToken, async () =>
            {
                using var trava = await EntrarNaTravaAsync(assinanteId, comAba.Token);
                var linhas = await ConferirParaAgirAsync(assinanteId, (int)ambiente, comAba.Token);
                var vigente = linhas.FirstOrDefault(l => Assinatura.EhVigente(l.ASN_STATUS));
                // Em dia (a própria conferência pode ter visto o pagamento agora): não orientar a cancelar
                if (vigente is { ASN_STATUS: StatusAssinatura.Ativa }) throw new Exception(MsgPagamentoConfirmado);
                if (vigente is not { ASN_STATUS: StatusAssinatura.Atrasada, ASN_ESTORNADA: false })
                    throw new Exception(MsgSemFatura);

                var cobrancas = await ListarCobrancasAsync(assinanteId, vigente.ASN_CODIGO!, MsgFalha, comAba.Token);
                var vencida = FaturaPagavel(cobrancas, vigente) ?? throw new Exception(MsgSemFatura);

                if (asaasClient.LinkDoAsaasValido(vencida.InvoiceUrl)) return vencida.InvoiceUrl!;

                logger.LogError("Fatura sem link válido. AssinanteId={AssinanteId}", assinanteId);
                throw new Exception(MsgFalha);
            });
        }
        finally
        {
            acessoCache.Invalidar(assinanteId);
        }
    }

    /// <summary>
    /// A cobrança vencida mais recente, se pagar ainda libera o acesso (vencida há menos de 1 mês); nulo se não há.
    /// </summary>
    private AsaasCobranca? FaturaPagavel(IReadOnlyList<AsaasCobranca> cobrancas, Assinatura vigente)
    {
        var vencida = cobrancas
            .Where(c => !c.Deleted && c.Status is "OVERDUE" or "DUNNING_REQUESTED")
            .MaxBy(c => c.DueDate);
        return vencida?.DueDate is { } vencimento
            && AsaasPagamentoCalculo.PagoAte(vencimento, vigente.ASN_PRIMEIRA_COBRANCA.Day) > DateOnly.FromDateTime(Agora)
                ? vencida
                : null;
    }

    /// <summary>Cobranças da conta no ambiente em uso, lidas do Asaas na hora (plano 36). Não grava nada.</summary>
    public async Task<IReadOnlyList<CobrancaHistoricoItem>> ObterHistoricoAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (settings.Ambiente is not { } ambiente) throw new Exception(AsaasClientes.MsgIndisponivel);

        using var prazo = new CancellationTokenSource(PrazoAntesDeCriar);
        using var comAba = CancellationTokenSource.CreateLinkedTokenSource(prazo.Token, cancellationToken);
        try
        {
            return await ProtegerAsync(assinanteId, "Historico", cancellationToken, async () =>
            {
                var linhas = await db.Assinaturas.AsNoTracking()
                    .Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == (int)ambiente && l.ASN_CODIGO != null)
                    .Select(l => new { l.ASN_CODIGO, l.ASN_VALOR })
                    .ToListAsync(comAba.Token);

                var itens = new List<CobrancaHistoricoItem>();
                foreach (var linha in linhas.DistinctBy(l => l.ASN_CODIGO))
                    foreach (var cobranca in await ListarCobrancasAsync(assinanteId, linha.ASN_CODIGO!, MsgHistorico, comAba.Token))
                    {
                        var situacao = SituacaoDaCobranca(cobranca.Status);
                        // A apagada não é mais devida; a paga, a estornada e a contestada aconteceram
                        if (cobranca.Deleted && situacao is not (SituacaoCobranca.Paga or SituacaoCobranca.Estornada or SituacaoCobranca.Contestada))
                            continue;
                        itens.Add(new CobrancaHistoricoItem
                        {
                            Vencimento = cobranca.DueDate!.Value,
                            Valor = cobranca.Value ?? linha.ASN_VALOR,
                            Situacao = situacao
                        });
                    }

                return (IReadOnlyList<CobrancaHistoricoItem>)[.. itens.OrderByDescending(i => i.Vencimento).Take(LimiteHistorico)];
            });
        }
        // Prazo estourado ou erro inesperado: o texto genérico fala em abrir o pagamento
        catch (Exception ex) when (ex.GetType() == typeof(Exception) && ex.Message == MsgFalha)
        {
            throw new Exception(MsgHistorico);
        }
    }

    private static SituacaoCobranca SituacaoDaCobranca(string? status) => status switch
    {
        "CONFIRMED" or "RECEIVED" or "RECEIVED_IN_CASH" or "DUNNING_RECEIVED" or "REFUND_REQUESTED" or "REFUND_IN_PROGRESS"
            => SituacaoCobranca.Paga,
        "PENDING" => SituacaoCobranca.AVencer,
        "OVERDUE" or "DUNNING_REQUESTED" => SituacaoCobranca.Vencida,
        "REFUNDED" => SituacaoCobranca.Estornada,
        "CHARGEBACK_REQUESTED" or "CHARGEBACK_DISPUTE" or "AWAITING_CHARGEBACK_REVERSAL" => SituacaoCobranca.Contestada,
        _ => SituacaoCobranca.EmAnalise
    };

    private async Task<IReadOnlyList<AsaasCobranca>> ListarCobrancasAsync(Guid assinanteId, string assinatura, string mensagem,
        CancellationToken cancellationToken)
    {
        try
        {
            return await asaasClient.ListarCobrancasAsync(assinatura, cancellationToken);
        }
        catch (AsaasException ex)
        {
            Registrar(assinanteId, "ConsultarCobrancas", ex);
            throw new Exception(mensagem);
        }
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
    /// Consulta as assinaturas e atualiza as linhas. Devolve se existe assinatura ativa no Asaas. Qualquer consulta com falha interrompe sem
    /// gravar.
    /// </summary>
    private async Task<bool> ConsultarEAtualizarAsync(Guid assinanteId, List<Assinatura> linhas, string? cliente,
        CancellationToken cancellationToken)
    {
        var (achadas, naoEncontradas) = await LerAssinaturasAsync(assinanteId, linhas, cliente, cancellationToken);
        return await AplicarAsync(assinanteId, linhas, achadas, naoEncontradas);
    }

    /// <summary>
    /// Só lê o Asaas: lista do cliente atual e do cliente da linha em aberto, e pelo código a linha vigente que não veio. Não altera nada.
    /// </summary>
    private async Task<(Dictionary<string, AsaasAssinatura> Achadas, int NaoEncontradas)> LerAssinaturasAsync(Guid assinanteId,
        List<Assinatura> linhas, string? cliente, CancellationToken cancellationToken)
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

        return (achadas, naoEncontradas);
    }

    /// <summary>
    /// Grava nas linhas o que foi lido. Devolve se existe assinatura ativa. Troca de cartão (plano 36): com a antiga e a nova ativas, remove a
    /// antiga e só com a remoção confirmada grava as duas linhas, juntas; sem confirmação, lança e nada é gravado.
    /// </summary>
    private async Task<bool> AplicarAsync(Guid assinanteId, List<Assinatura> linhas, Dictionary<string, AsaasAssinatura> achadas,
        int naoEncontradas)
    {
        var aguardando = Aguardando(linhas);
        var vigentes = linhas.Where(l => Assinatura.EhVigente(l.ASN_STATUS)).ToList();
        // Checkout de troca: a linha Aguardando ao lado de uma vigente
        var troca = vigentes.Count > 0 ? aguardando : null;

        // Removida primeiro (ela volta como INACTIVE), depois o status
        var presentes = achadas.Values.Where(a => !a.Deleted).ToList();
        var ativas = presentes.Where(a => a.Status == "ACTIVE").ToList();
        var estranhas = presentes.Count(a => a.Status is not ("ACTIVE" or "EXPIRED"));

        // Só exatamente duas: a da linha vigente e a nascida do Checkout da troca. Qualquer outro caso é pendência
        if (ativas.Count == 2 && estranhas == 0 && naoEncontradas == 0 && troca is not null && vigentes.Count == 1
            && ativas.SingleOrDefault(a => a.Id == vigentes[0].ASN_CODIGO) is { } antiga
            && ativas.Single(a => a != antiga).CheckoutSession == troca.ASN_CHECKOUT
            && antiga.CheckoutSession != troca.ASN_CHECKOUT)
        {
            if (await RemoverEConfirmarAsync(assinanteId, [antiga]) > 0)
            {
                logger.LogError("Troca de cartão com duas assinaturas ativas: a antiga não foi removida. AssinanteId={AssinanteId}",
                    assinanteId);
                await GravarPendenciaAsync(assinanteId, PendenciaAssinatura.DuasAssinaturas);
                throw new Exception(MsgFalha);
            }

            ativas.Remove(antiga);
        }

        if (ativas.Count > 1 || estranhas > 0 || naoEncontradas > 0)
        {
            logger.LogWarning(
                "Pendência na assinatura. AssinanteId={AssinanteId} Ativas={Ativas} OutroStatus={OutroStatus} NaoEncontradas={NaoEncontradas}",
                assinanteId, ativas.Count, estranhas, naoEncontradas);
            _motivo = ResultadoConferencia.Pendencia;
            await GravarPendenciaAsync(assinanteId, TipoDaPendencia(presentes, naoEncontradas));
            throw new Exception(MsgPendencia);
        }

        // Assinatura que não veio do Checkout em aberto (ex.: criada à mão no painel): fecha o Checkout antes de aceitá-la, para ninguém pagar
        // os dois. A da própria linha vigente não conta: o Checkout aberto ao lado dela é a troca de cartão
        if (ativas.Count == 1 && aguardando is not null && aguardando.ASN_CHECKOUT != ativas[0].CheckoutSession
            && !vigentes.Any(l => l.ASN_CODIGO == ativas[0].Id) && EmAberto(aguardando))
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

            // Nova da troca já removida ou encerrada: o Checkout foi usado e a antiga continua
            if (troca is { ASN_STATUS: StatusAssinatura.Aguardando }
                && achadas.Values.FirstOrDefault(a => a.CheckoutSession == troca.ASN_CHECKOUT) is { } daTroca && daTroca.Id != ativa.Id
                && (daTroca.Deleted || daTroca.Status != "ACTIVE"))
            {
                troca.ASN_STATUS = StatusAssinatura.Cancelada;
                troca.ASN_CODIGO = daTroca.Id;
                troca.ASN_CHECKOUT_LINK = null;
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
                a.ASS_TESTE_ATE, a.ASS_TELEFONE, a.ASS_ASAAS_CLIENTE, a.ASS_ASAAS_AMBIENTE, a.ASS_ATIVO))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new Exception(MsgFalha);

    /// <summary>Linhas da conta no ambiente em uso, rastreadas, da mais nova para a mais antiga.</summary>
    private async Task<List<Assinatura>> LerLinhasAsync(Guid assinanteId, int ambiente, CancellationToken cancellationToken) =>
        await db.Assinaturas.Where(l => l.ASN_ASSINANTE_ID == assinanteId && l.ASN_AMBIENTE == ambiente)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(cancellationToken);

    /// <summary>Data da próxima cobrança de uma vigente: o "pago até" ou, sem ele, a primeira cobrança.</summary>
    private static DateOnly ProximaCobranca(Assinatura vigente) => vigente.ASN_PAGO_ATE ?? vigente.ASN_PRIMEIRA_COBRANCA;

    /// <summary>A linha do Checkout de troca que ainda pode ser pago; nulo se não há.</summary>
    private Assinatura? TrocaAberta(List<Assinatura> linhas) =>
        linhas.Any(l => Assinatura.EhVigente(l.ASN_STATUS)) && Aguardando(linhas) is { } aberta && EmAberto(aberta) ? aberta : null;

    private static DateOnly? MaiorPagoAte(IEnumerable<Assinatura> linhas) => linhas.Max(l => l.ASN_PAGO_ATE);

    private static Assinatura? Aguardando(List<Assinatura> linhas) =>
        linhas.FirstOrDefault(l => l.ASN_STATUS == StatusAssinatura.Aguardando);

    /// <summary>Pode ainda ser pago: tem link e não passaram 10 minutos da validade.</summary>
    private bool EmAberto(Assinatura linha) =>
        !string.IsNullOrEmpty(linha.ASN_CHECKOUT_LINK) && Agora <= linha.ASN_CHECKOUT_VALIDADE + MargemParaDarPorFechado;

    /// <summary>Tem link e nenhuma conferência boa feita depois de ele deixar de valer (plano 37).</summary>
    private static bool SemConferenciaAposVencer(Assinatura linha) =>
        !string.IsNullOrEmpty(linha.ASN_CHECKOUT_LINK)
            && !(linha.ASN_CONFERIDA_EM > linha.ASN_CHECKOUT_VALIDADE + MargemParaDarPorFechado);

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
