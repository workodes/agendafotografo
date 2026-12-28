using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.Emails;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>
/// Processa em segundo plano os avisos do Asaas e faz a conferência diária (plano 34). Acorda quando chega aviso e, por segurança, a cada
/// minuto; o que está pendente fica no banco, então sobrevive a reinício. Aviso e conferência diária usam o mesmo método
/// (<see cref="Assinaturas.AtualizarPagamentoAsync"/>): o aviso só diz qual conta mudou, nunca se decide pelo tipo dele. Sem o pagamento
/// configurado, não faz nada. De hora em hora, envia os e-mails de acesso (plano 35). Log só com <c>AssinanteId</c>, tipo do erro e quantidades.
/// </summary>
/// <remarks>
/// Roda dentro do processo da API. Se um dia ela for publicada no IIS, ativar <c>AlwaysRunning</c>, <c>Idle Time-out = 0</c> e
/// <c>Preload Enabled</c>, senão a rotina para quando ninguém acessa o sistema. No Docker atual não é preciso.
/// </remarks>
public class AsaasEventosProcessador(
    IServiceScopeFactory escopos,
    AsaasEventosSinal sinal,
    AsaasSettings settings,
    ILogger<AsaasEventosProcessador> logger) : BackgroundService
{
    private const int AvisosPorRodada = 500;
    private const int ContasPorConferencia = 20;
    private const int FalhasParaDesistir = 8;
    private const int DiasParaGuardarAviso = 90;

    /// <summary>Espera depois da 1ª, 2ª... falha; a última vale para as seguintes.</summary>
    private static readonly TimeSpan[] Esperas =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(60), TimeSpan.FromHours(6)
    ];

    private readonly IServiceScopeFactory _escopos = escopos;
    private readonly AsaasEventosSinal _sinal = sinal;
    private readonly AsaasSettings _settings = settings;
    private readonly ILogger<AsaasEventosProcessador> _logger = logger;

    private DateTime _proximaConferencia;
    private DateTime _proximaLimpeza;
    private DateTime _proximosEmails;

    public TimeProvider Relogio { get; init; } = TimeProvider.System;

    /// <summary>Espera depois de um aviso, para juntar os que chegam em sequência.</summary>
    public TimeSpan EsperaParaJuntar { get; init; } = TimeSpan.FromSeconds(3);

    public TimeSpan PausaEntreContas { get; init; } = TimeSpan.FromSeconds(2);

    public TimeSpan Intervalo { get; init; } = TimeSpan.FromMinutes(1);

    private DateTime Agora => Relogio.GetLocalNow().DateTime;

    private sealed record Aviso(Guid Id, string? Cliente, int Tentativas);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_settings.Ambiente is null) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A primeira volta é imediata: retoma o que ficou pendente
                await ExecutarRodadaAsync(stoppingToken);
                if (await _sinal.EsperarAsync(Intervalo, stoppingToken))
                    await Task.Delay(EsperaParaJuntar, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError("Falha no processamento do Asaas. Erro={Erro}", ex.GetType().Name);
                // Sem a espera do sinal, um erro repetido viraria um laço apertado
                try { await Task.Delay(Intervalo, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    /// <summary>
    /// Avisos pendentes, depois a conferência diária (no máximo uma vez por intervalo), a limpeza (uma vez por dia) e os e-mails de acesso
    /// (plano 35, uma vez por hora).
    /// </summary>
    public async Task ExecutarRodadaAsync(CancellationToken cancellationToken)
    {
        if (_settings.Ambiente is not { } ambiente) return;

        var seguir = await IsolarAsync("Avisos", () => ProcessarAvisosAsync((int)ambiente, cancellationToken), cancellationToken);

        if (seguir && Agora >= _proximaConferencia)
        {
            _proximaConferencia = Agora + Intervalo;
            await IsolarAsync("ConferenciaDiaria", () => ConferirContasAsync((int)ambiente, cancellationToken), cancellationToken);
        }

        if (Agora >= _proximaLimpeza)
        {
            await IsolarAsync("Limpeza", async () =>
            {
                await LimparAsync(cancellationToken);
                _proximaLimpeza = Agora.AddDays(1);
                return true;
            }, cancellationToken);
        }

        // Parte isolada (plano 35): não depende do resultado das anteriores
        if (Agora >= _proximosEmails)
        {
            _proximosEmails = Agora.AddHours(1);
            await IsolarAsync("EmailsDeAcesso", async () =>
            {
                await using var escopo = _escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<EmailsAcesso>().EnviarAsync(cancellationToken);
                return true;
            }, cancellationToken);
        }
    }

    /// <summary>Um erro numa parte não impede as outras. Devolve <c>false</c> quando a rodada deve parar (429, 401 ou 403).</summary>
    private async Task<bool> IsolarAsync(string parte, Func<Task<bool>> acao, CancellationToken cancellationToken)
    {
        try
        {
            return await acao();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("Falha no processamento do Asaas. Parte={Parte} Erro={Erro}", parte, ex.GetType().Name);
            return true;
        }
    }

    private async Task<bool> ProcessarAvisosAsync(int ambiente, CancellationToken cancellationToken)
    {
        await using var escopo = _escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<EfDbContext>();

        var agora = Agora;
        var avisos = await db.AsaasEventos.AsNoTracking()
            .Where(x => x.AEV_PROCESSADO_EM == null && (x.AEV_PROXIMA_TENTATIVA == null || x.AEV_PROXIMA_TENTATIVA <= agora))
            .OrderBy(x => x.CreatedAt)
            .Take(AvisosPorRodada)
            .Select(x => new Aviso(x.Id, x.AEV_CLIENTE, x.AEV_TENTATIVAS))
            .ToListAsync(cancellationToken);
        if (avisos.Count == 0) return true;

        // Agrupa por conta: vários avisos, uma consulta
        var porConta = new Dictionary<Guid, List<Aviso>>();
        foreach (var grupo in avisos.GroupBy(x => x.Cliente))
        {
            if (string.IsNullOrEmpty(grupo.Key))
            {
                await ConcluirAsync(db, [.. grupo], "SemCliente", cancellationToken);
                continue;
            }

            // Uma consulta por cliente, com parâmetro: uma lista de códigos poderia sair escrita no SQL do log
            if (await ContaDoClienteAsync(db, grupo.Key, ambiente, cancellationToken) is not { } assinanteId)
            {
                await ConcluirAsync(db, [.. grupo], "ClienteDesconhecido", cancellationToken);
                continue;
            }

            if (!porConta.TryGetValue(assinanteId, out var daConta)) porConta[assinanteId] = daConta = [];
            daConta.AddRange(grupo);
        }

        _logger.LogInformation("Avisos do Asaas a processar. Avisos={Avisos} Contas={Contas}", avisos.Count, porConta.Count);

        // Só os avisos lidos acima são marcados: os que chegarem durante a consulta ficam para a volta seguinte
        foreach (var (assinanteId, daConta) in porConta)
        {
            var resultado = await AtualizarContaAsync(assinanteId, cancellationToken);
            switch (resultado)
            {
                case ResultadoConferencia.Atualizada:
                    await ConcluirAsync(db, daConta, null, cancellationToken);
                    break;
                case ResultadoConferencia.Pendencia:
                    await ConcluirAsync(db, daConta, nameof(ResultadoConferencia.Pendencia), cancellationToken);
                    break;
                default:
                    await AdiarAsync(db, daConta, resultado.ToString(), cancellationToken);
                    break;
            }

            if (resultado == ResultadoConferencia.LimiteOuChaveRecusada) return false;
        }

        return true;
    }

    /// <summary>Pelo código do cliente no ambiente em uso, na conta ou numa assinatura (o cliente pode ter sido refeito).</summary>
    private static async Task<Guid?> ContaDoClienteAsync(EfDbContext db, string cliente, int ambiente, CancellationToken cancellationToken)
        => await db.Assinantes.AsNoTracking()
               .Where(a => a.ASS_ASAAS_AMBIENTE == ambiente && a.ASS_ASAAS_CLIENTE == cliente)
               .Select(a => (Guid?)a.Id)
               .FirstOrDefaultAsync(cancellationToken)
           ?? await db.Assinaturas.AsNoTracking()
               .Where(l => l.ASN_AMBIENTE == ambiente && l.ASN_CLIENTE == cliente)
               .Select(l => (Guid?)l.ASN_ASSINANTE_ID)
               .FirstOrDefaultAsync(cancellationToken);

    private async Task<ResultadoConferencia> AtualizarContaAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        try
        {
            // Um escopo por conta: nada rastreado de uma passa para a outra
            await using var escopo = _escopos.CreateAsyncScope();
            return await escopo.ServiceProvider.GetRequiredService<Assinaturas>()
                .AtualizarPagamentoAsync(assinanteId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError("Falha ao conferir a conta. AssinanteId={AssinanteId} Erro={Erro}", assinanteId, ex.GetType().Name);
            return ResultadoConferencia.Falha;
        }
    }

    private async Task ConcluirAsync(EfDbContext db, List<Aviso> avisos, string? erro, CancellationToken cancellationToken)
    {
        var ids = avisos.Select(x => x.Id).ToList();
        DateTime? agora = Agora;
        await db.AsaasEventos.Where(x => ids.Contains(x.Id)).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.AEV_PROCESSADO_EM, agora)
            .SetProperty(x => x.AEV_PROXIMA_TENTATIVA, (DateTime?)null)
            .SetProperty(x => x.AEV_ERRO, erro)
            .SetProperty(x => x.UpdatedAt, agora), cancellationToken);
    }

    /// <summary>Nova tentativa em 1, 5, 15 e 60 minutos e depois a cada 6 h; na oitava falha desiste (a conferência diária assume).</summary>
    private async Task AdiarAsync(EfDbContext db, List<Aviso> avisos, string erro, CancellationToken cancellationToken)
    {
        foreach (var grupo in avisos.GroupBy(x => x.Tentativas))
        {
            var tentativas = grupo.Key + 1;
            var ids = grupo.Select(x => x.Id).ToList();
            DateTime? agora = Agora;
            var desistir = tentativas >= FalhasParaDesistir;
            DateTime? processado = desistir ? agora : null;
            DateTime? proxima = desistir ? null : agora + Esperas[Math.Min(tentativas, Esperas.Length) - 1];

            await db.AsaasEventos.Where(x => ids.Contains(x.Id)).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.AEV_TENTATIVAS, tentativas)
                .SetProperty(x => x.AEV_PROCESSADO_EM, processado)
                .SetProperty(x => x.AEV_PROXIMA_TENTATIVA, proxima)
                .SetProperty(x => x.AEV_ERRO, erro)
                .SetProperty(x => x.UpdatedAt, agora), cancellationToken);
        }
    }

    /// <summary>
    /// Conferência diária: até 20 contas com conferência vencida (nula = vencida), uma por vez. Entram as vigentes, as canceladas com mês pago
    /// ainda valendo ou alteradas nos últimos 2 dias (plano 36) e as Aguardando cujo Checkout venceu há mais de 10 minutos e menos de 2 dias (aviso perdido de quem pagou e não voltou).
    /// Cada conferência marca a próxima (24 h; 1 h se falhar), então nada é consultado a cada minuto.
    /// </summary>
    private async Task<bool> ConferirContasAsync(int ambiente, CancellationToken cancellationToken)
    {
        List<Guid> contas;
        await using (var escopo = _escopos.CreateAsyncScope())
        {
            var db = escopo.ServiceProvider.GetRequiredService<EfDbContext>();
            var agora = Agora;
            var hoje = DateOnly.FromDateTime(agora);
            var vencidoDesde = agora.AddDays(-2);
            var vencidoAte = agora.AddMinutes(-10);

            contas = await db.Assinaturas.AsNoTracking()
                .Where(l => l.ASN_AMBIENTE == ambiente
                    && (l.ASN_PROXIMA_CONFERENCIA == null || l.ASN_PROXIMA_CONFERENCIA <= agora)
                    && (Assinatura.StatusVigentes.Contains(l.ASN_STATUS)
                        // Cancelada há pouco entra mesmo sem mês pago: um pagamento aprovado junto com o cancelamento não se perde
                        || (l.ASN_STATUS == StatusAssinatura.Cancelada && (l.ASN_PAGO_ATE >= hoje || l.UpdatedAt >= vencidoDesde))
                        || (l.ASN_STATUS == StatusAssinatura.Aguardando
                            && l.ASN_CHECKOUT_VALIDADE <= vencidoAte && l.ASN_CHECKOUT_VALIDADE >= vencidoDesde)))
                .GroupBy(l => l.ASN_ASSINANTE_ID)
                .Select(g => new { Id = g.Key, Quando = g.Min(l => l.ASN_PROXIMA_CONFERENCIA) })
                .OrderBy(x => x.Quando)
                .Take(ContasPorConferencia)
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);
        }

        for (var i = 0; i < contas.Count; i++)
        {
            if (i > 0) await Task.Delay(PausaEntreContas, cancellationToken);
            if (await AtualizarContaAsync(contas[i], cancellationToken) == ResultadoConferencia.LimiteOuChaveRecusada) return false;
        }

        return true;
    }

    private async Task LimparAsync(CancellationToken cancellationToken)
    {
        await using var escopo = _escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<EfDbContext>();
        var limite = Agora.AddDays(-DiasParaGuardarAviso);
        var apagados = await db.AsaasEventos.Where(x => x.AEV_PROCESSADO_EM != null && x.CreatedAt < limite)
            .ExecuteDeleteAsync(cancellationToken);
        if (apagados > 0) _logger.LogInformation("Avisos antigos do Asaas apagados. Quantidade={Quantidade}", apagados);
    }
}
