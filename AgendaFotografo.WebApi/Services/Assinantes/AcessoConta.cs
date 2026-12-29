using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.Asaas;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Assinantes;

/// <summary>O que de uma assinatura entra na decisão de acesso.</summary>
public sealed record AssinaturaAcesso(int Ambiente, StatusAssinatura Status, DateOnly PrimeiraCobranca, DateOnly? PagoAte = null,
    bool Estornada = false, DateTime? ConferidaEm = null);

/// <summary>Dados de uma conta usados na decisão de acesso (é o que o cache guarda).</summary>
public sealed record DadosAcesso(TipoAssinante Tipo, bool TemPlano, decimal PlanoValor, RecorrenciaPlano Recorrencia, DateOnly? TesteAte,
    IReadOnlyList<AssinaturaAcesso> Assinaturas);

/// <summary>Um plano em que a conta poderia entrar, com a data de teste que ela teria lá (plano 37).</summary>
public sealed record PlanoParaEntrar(Guid Id, decimal Valor, RecorrenciaPlano Recorrencia, DateOnly? TesteAte);

/// <summary>
/// Resultado da decisão. <c>Ate</c> é o último dia do prazo (nulo quando bloqueada ou sem prazo). Enquanto falta a prova para bloquear,
/// ele pode ser uma data passada. <c>Referencia</c> identifica a ocasião do aviso ou do bloqueio para os e-mails: é o vencimento (ou o fim do
/// teste), que não anda enquanto o atraso é o mesmo; nula sem aviso nem bloqueio. <c>Motivo</c> (plano 37) só vem com a conta bloqueada.
/// </summary>
public sealed record Acesso(bool Bloqueado, AcessoAviso? Aviso = null, DateOnly? Ate = null, DateOnly? Referencia = null,
    MotivoBloqueio? Motivo = null)
{
    public static readonly Acesso Liberado = new(false);
}

/// <summary>
/// Ponto ÚNICO que decide o acesso por falta de pagamento (plano 35): filtro, login, vagas e e-mails usam este serviço. A regra é a tabela
/// "Quem está em dia" do plano e está em <see cref="Avaliar"/> (função pura). Só vale com <c>Asaas:BloqueioLigado</c> e o pagamento
/// configurado; fora disso o banco nem é lido. Falha de leitura libera, não vai ao cache e loga só o <c>AssinanteId</c> (ou a quantidade) e
/// o tipo do erro. Não altera <c>ASS_ATIVO</c>, tipo, plano nem role.
/// </summary>
public class AcessoConta(EfDbContext db, AsaasSettings settings, AcessoContaCache cache, ILogger<AcessoConta> logger)
{
    /// <summary>Dias depois do "pago até" (ou da primeira cobrança) em que a conta ainda é liberada.</summary>
    public const int DiasTolerancia = 5;

    private const int DiasParaAvisarTeste = 3;
    private const int DiasSemConfirmacaoParaAvisar = 2;

    /// <summary>Relógio local.</summary>
    public TimeProvider Relogio { get; init; } = TimeProvider.System;

    /// <summary>Bloqueio ligado e pagamento configurado. Fora disso ninguém é bloqueado nem avisado.</summary>
    public bool RegraAtiva => settings.BloqueioLigado && settings.Ambiente is not null;

    private DateOnly Hoje => DateOnly.FromDateTime(Relogio.GetLocalNow().DateTime);

    /// <summary>Acesso de uma conta (dados com cache de 30 s).</summary>
    public async Task<Acesso> ObterAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        if (!RegraAtiva) return Acesso.Liberado;
        try
        {
            var dados = await cache.ObterAsync(assinanteId,
                async () => (await LerAsync([assinanteId], AmbienteEmUso, cancellationToken)).GetValueOrDefault(assinanteId));
            return dados is null ? Acesso.Liberado : Decidir(dados);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("Falha ao ler o acesso da conta. AssinanteId={AssinanteId} Erro={Erro}", assinanteId, ex.GetType().Name);
            return Acesso.Liberado;
        }
    }

    /// <summary>Para as respostas da API: o <c>Ate</c> nunca é anterior a hoje (enquanto falta a prova, a data real já passou).</summary>
    public async Task<Acesso> ObterParaTelaAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        var acesso = await ObterAsync(assinanteId, cancellationToken);
        var hoje = Hoje;
        return acesso.Ate < hoje ? acesso with { Ate = hoje } : acesso;
    }

    /// <summary>Acesso de várias contas numa leitura só, direto do banco. Conta que não vier no resultado está liberada.</summary>
    public async Task<IReadOnlyDictionary<Guid, Acesso>> ObterVariasAsync(IReadOnlyCollection<Guid> assinanteIds,
        CancellationToken cancellationToken)
    {
        if (!RegraAtiva || assinanteIds.Count == 0) return new Dictionary<Guid, Acesso>();
        try
        {
            return (await LerAsync([.. assinanteIds.Distinct()], AmbienteEmUso, cancellationToken))
                .ToDictionary(x => x.Key, x => Decidir(x.Value));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("Falha ao ler o acesso das contas. Quantidade={Quantidade} Erro={Erro}", assinanteIds.Count, ex.GetType().Name);
            return new Dictionary<Guid, Acesso>();
        }
    }

    /// <summary>Ambiente das leituras do Admin (plano 37): o em uso ou, sem chave, o de produção.</summary>
    public int AmbienteDoAdmin => (int)(settings.Ambiente ?? AmbienteAsaas.Producao);

    /// <summary>
    /// <b>Só para as telas do Admin</b> (plano 37): avalia como se o bloqueio estivesse ligado, com ou sem chave, direto do banco e sem
    /// cache. Nunca usar para barrar, avisar ou esconder algo de uma conta: para isso são <see cref="ObterAsync"/> e
    /// <see cref="ObterVariasAsync"/>. Falha de leitura sobe para quem chamou (a lista não pode sair com total errado).
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, Acesso>> AvaliarParaAdminAsync(IReadOnlyCollection<Guid> assinanteIds,
        CancellationToken cancellationToken)
    {
        if (assinanteIds.Count == 0) return new Dictionary<Guid, Acesso>();
        var ambiente = AmbienteDoAdmin;
        var hoje = Hoje;
        return (await LerAsync([.. assinanteIds.Distinct()], ambiente, cancellationToken))
            .ToDictionary(x => x.Key, x => Avaliar(x.Value, bloqueioLigado: true, ambiente, hoje));
    }

    /// <summary>
    /// Em quais planos a conta entraria bloqueada (plano 37, lista do upgrade do Gratuito), pela mesma <see cref="Avaliar"/> e com as
    /// assinaturas que ela já tem (mês pago conta). Vazio com o bloqueio desligado.
    /// </summary>
    public async Task<HashSet<Guid>> PlanosQueEntrariamBloqueadosAsync(Guid assinanteId, IReadOnlyList<PlanoParaEntrar> planos,
        CancellationToken cancellationToken)
    {
        if (!RegraAtiva) return [];
        var ambiente = AmbienteEmUso;
        var hoje = Hoje;
        var dados = (await LerAsync([assinanteId], ambiente, cancellationToken)).GetValueOrDefault(assinanteId);
        if (dados is null) return [];

        return [.. planos.Where(p => Avaliar(dados with
            {
                Tipo = TipoAssinante.Coordenador, TemPlano = true, PlanoValor = p.Valor, Recorrencia = p.Recorrencia, TesteAte = p.TesteAte
            }, settings.BloqueioLigado, ambiente, hoje).Bloqueado)
            .Select(p => p.Id)];
    }

    private int AmbienteEmUso => (int)settings.Ambiente!.Value;

    private Acesso Decidir(DadosAcesso dados) => Avaliar(dados, settings.BloqueioLigado, (int?)settings.Ambiente, Hoje);

    private async Task<Dictionary<Guid, DadosAcesso>> LerAsync(List<Guid> ids, int ambiente, CancellationToken cancellationToken)
    {
        var contas = await db.Assinantes.AsNoTracking().Where(a => ids.Contains(a.Id))
            .Select(a => new
            {
                a.Id,
                a.ASS_TIPO,
                TemPlano = a.Plano != null,
                Valor = a.Plano != null ? a.Plano.PLA_VALOR : 0m,
                Recorrencia = a.Plano != null ? a.Plano.PLA_RECORRENCIA : RecorrenciaPlano.Mensal,
                a.ASS_TESTE_ATE
            })
            .ToListAsync(cancellationToken);

        var linhas = (await db.Assinaturas.AsNoTracking()
                .Where(l => ids.Contains(l.ASN_ASSINANTE_ID) && l.ASN_AMBIENTE == ambiente)
                .Select(l => new
                {
                    l.ASN_ASSINANTE_ID,
                    Dados = new AssinaturaAcesso(l.ASN_AMBIENTE, l.ASN_STATUS, l.ASN_PRIMEIRA_COBRANCA, l.ASN_PAGO_ATE, l.ASN_ESTORNADA,
                        l.ASN_CONFERIDA_EM)
                })
                .ToListAsync(cancellationToken))
            .ToLookup(l => l.ASN_ASSINANTE_ID, l => l.Dados);

        return contas.ToDictionary(c => c.Id,
            c => new DadosAcesso(c.ASS_TIPO, c.TemPlano, c.Valor, c.Recorrencia, c.ASS_TESTE_ATE, [.. linhas[c.Id]]));
    }

    /// <summary>A tabela "Quem está em dia" (plano 35). Os números nos comentários são as linhas dela.</summary>
    /// <param name="ambiente">Ambiente do Asaas em uso; nulo = pagamento desligado ou inválido.</param>
    public static Acesso Avaliar(DadosAcesso dados, bool bloqueioLigado, int? ambiente, DateOnly hoje)
    {
        // 1 e 2
        if (!bloqueioLigado || ambiente is null) return Acesso.Liberado;
        if (dados.Tipo == TipoAssinante.Fotografo || !dados.TemPlano
            || Asaas.Assinaturas.MotivoDoPlano(dados.PlanoValor, dados.Recorrencia) is not null)
            return Acesso.Liberado;

        var linhas = dados.Assinaturas.Where(l => l.Ambiente == ambiente).ToList();
        var vigentes = linhas.Where(l => Assinatura.EhVigente(l.Status)).ToList();

        // 4: "Sem prazo" sem assinatura vigente (uma Cancelada antiga não anula)
        if (dados.TesteAte is null && vigentes.Count == 0) return Acesso.Liberado;

        // 3, 5, 6 e 8: vale o maior prazo
        var liberado = dados.TesteAte >= hoje;
        var ate = liberado ? dados.TesteAte : null;
        foreach (var linha in linhas)
        {
            DateOnly limite;
            var faltaProva = false;
            if (Assinatura.EhVigente(linha.Status))
            {
                // 7: primeiro pagamento desfeito não dá prazo nenhum
                if (linha.PagoAte is null && linha.Estornada) continue;

                limite = (linha.PagoAte ?? linha.PrimeiraCobranca).AddDays(DiasTolerancia);
                // Só bloqueia com uma conferência boa feita depois do fim do prazo
                faltaProva = linha.ConferidaEm is not { } conferida || DateOnly.FromDateTime(conferida) <= limite;
            }
            else if (linha.Status == StatusAssinatura.Cancelada && linha.PagoAte is { } pago)
            {
                limite = pago;
            }
            else
            {
                continue;
            }

            if (hoje > limite && !faltaProva) continue;
            liberado = true;
            if (ate is null || limite > ate) ate = limite;
        }

        // 7 e 9
        if (!liberado)
        {
            // Aguardando não conta. A primeira cobrança das demais mantém a referência estável mesmo se a assinatura for cancelada
            var vencimentos = linhas.Where(l => l.Status != StatusAssinatura.Aguardando)
                .Select(l => (DateOnly?)(l.PagoAte ?? l.PrimeiraCobranca))
                .Append(dados.TesteAte);
            return new Acesso(true, Referencia: vencimentos.Max(), Motivo: MotivoDoBloqueio(dados.TesteAte, linhas, vigentes));
        }

        AcessoAviso? aviso = null;
        DateOnly? referencia = null;
        if (vigentes.Count == 0)
        {
            // Com um mês pago que passa do fim do teste, o teste terminando não muda nada
            if (dados.TesteAte >= hoje && ate == dados.TesteAte
                && TesteGratis.DiasRestantes(dados.TesteAte, hoje) <= DiasParaAvisarTeste)
            {
                aviso = AcessoAviso.TesteTerminando;
                referencia = dados.TesteAte;
            }
        }
        else
        {
            referencia = vigentes
                .Where(l => l.Status == StatusAssinatura.Atrasada
                    || hoje >= (l.PagoAte ?? l.PrimeiraCobranca).AddDays(DiasSemConfirmacaoParaAvisar))
                .Max(l => (DateOnly?)(l.PagoAte ?? l.PrimeiraCobranca));
            if (referencia is not null) aviso = AcessoAviso.PagamentoPendente;
        }

        return new Acesso(false, aviso, ate, referencia);
    }

    /// <summary>
    /// Só explica um bloqueio já decidido (plano 37). Com assinatura vigente, o motivo é o pagamento. Sem ela, vale o que terminou por
    /// último: a assinatura cancelada (mês pago ou primeira cobrança depois do fim do teste) ou o teste (inclusive um prazo novo dado depois
    /// do cancelamento).
    /// </summary>
    private static MotivoBloqueio MotivoDoBloqueio(DateOnly? testeAte, List<AssinaturaAcesso> linhas, List<AssinaturaAcesso> vigentes)
    {
        if (vigentes.Count > 0)
            return vigentes.Any(l => l.PagoAte is null && l.Estornada)
                ? MotivoBloqueio.PagamentoDesfeito
                : MotivoBloqueio.PagamentoEmAtraso;

        var cancelada = linhas.Where(l => l.Status == StatusAssinatura.Cancelada)
            .OrderByDescending(l => l.PagoAte ?? l.PrimeiraCobranca)
            .FirstOrDefault();
        if (cancelada is null || testeAte > (cancelada.PagoAte ?? cancelada.PrimeiraCobranca)) return MotivoBloqueio.TesteVencido;
        return cancelada.PagoAte is null && cancelada.Estornada ? MotivoBloqueio.PagamentoDesfeito : MotivoBloqueio.AssinaturaCancelada;
    }
}
