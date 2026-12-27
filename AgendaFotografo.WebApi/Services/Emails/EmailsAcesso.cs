using System.Globalization;
using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.CrossCutting.Services.Mail;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.Assinantes;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Emails;

/// <summary>
/// E-mails de acesso (plano 35): teste terminando, pagamento não confirmado e acesso bloqueado. Chamado de hora em hora pela rotina
/// <c>AsaasEventosProcessador</c>. Só com o bloqueio ativo E o e-mail ligado (senão não envia nem marca), para conta ativa com e-mail
/// confirmado. Quem decide o que avisar é o <see cref="AcessoConta"/>. A marca <c>ASS_ULTIMO_AVISO</c> é gravada antes de enfileirar, por
/// atualização condicional, e desfeita se a fila recusar. Log só com quantidades, <c>AssinanteId</c> e tipo do erro.
/// </summary>
public class EmailsAcesso(
    EfDbContext db,
    AcessoConta acessoConta,
    EmailModelos modelos,
    FilaEmail fila,
    IEmailService emailService,
    AsaasSettings settings,
    ILogger<EmailsAcesso> logger)
{
    private const int ContasPorLeitura = 200;

    /// <summary>Duas referências até esta distância são a mesma ocasião (a cobrança é mensal).</summary>
    public const int DiasDaMesmaOcasiao = 15;

    /// <summary>Relógio local.</summary>
    public TimeProvider Relogio { get; init; } = TimeProvider.System;

    public async Task EnviarAsync(CancellationToken cancellationToken)
    {
        if (!acessoConta.RegraAtiva || !emailService.Ligado) return;

        var ambiente = (int)settings.Ambiente!.Value;
        var ids = await Candidatas(ambiente).ToListAsync(cancellationToken);
        var enfileirados = 0;

        foreach (var lote in ids.Chunk(ContasPorLeitura))
        {
            var acessos = await acessoConta.ObterVariasAsync(lote, cancellationToken);
            foreach (var (assinanteId, acesso) in acessos)
            {
                if (TipoDe(acesso) is not { } tipo || acesso.Referencia is not { } referencia) continue;
                try
                {
                    var enviado = await EnviarContaAsync(assinanteId, tipo, referencia, acesso, cancellationToken);
                    if (enviado is null) return; // fila cheia: a próxima rodada tenta de novo
                    if (enviado.Value) enfileirados++;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogError("Falha no e-mail de acesso. AssinanteId={AssinanteId} Erro={Erro}", assinanteId, ex.GetType().Name);
                }
            }
        }

        if (enfileirados > 0) logger.LogInformation("E-mails de acesso enfileirados. Quantidade={Quantidade}", enfileirados);
    }

    /// <summary>Contas que podem ter o que avisar: ativas, com plano pago, e com teste ou assinatura no ambiente.</summary>
    public IQueryable<Guid> Candidatas(int ambiente) => db.Assinantes.AsNoTracking()
        .Where(a => a.ASS_ATIVO && a.ASS_TIPO == TipoAssinante.Coordenador && a.Plano != null && a.Plano.PLA_VALOR > 0
            && (a.ASS_TESTE_ATE != null || db.Assinaturas.Any(l => l.ASN_ASSINANTE_ID == a.Id && l.ASN_AMBIENTE == ambiente
                && l.ASN_STATUS != StatusAssinatura.Aguardando)))
        .OrderBy(a => a.Id)
        .Select(a => a.Id);

    private static TipoEmailConta? TipoDe(Acesso acesso) => acesso.Bloqueado ? TipoEmailConta.AcessoBloqueado : acesso.Aviso switch
    {
        AcessoAviso.TesteTerminando => TipoEmailConta.TesteTerminando,
        AcessoAviso.PagamentoPendente => TipoEmailConta.PagamentoPendente,
        _ => null
    };

    private static int Estagio(TipoEmailConta tipo) => tipo switch
    {
        TipoEmailConta.TesteTerminando => 1,
        TipoEmailConta.PagamentoPendente => 2,
        _ => 3
    };

    /// <summary>
    /// A marca a gravar, ou nula se este e-mail não deve sair. Guarda "estágio|referência". Sai se não há marca, se a referência passou a
    /// marcada em mais de <see cref="DiasDaMesmaOcasiao"/> dias (nova ocasião) ou se o estágio subiu (teste, pagamento, bloqueio). A
    /// referência marcada nunca volta, então dois avisos não ficam se alternando.
    /// </summary>
    public static string? NovaMarca(string? anterior, TipoEmailConta tipo, DateOnly referencia)
    {
        var estagio = Estagio(tipo);
        var partes = anterior?.Split('|');
        if (partes is [var textoEstagio, var textoData] && int.TryParse(textoEstagio, out var estagioAnterior)
            && DateOnly.TryParseExact(textoData, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dataAnterior))
        {
            var novaOcasiao = referencia.DayNumber - dataAnterior.DayNumber > DiasDaMesmaOcasiao;
            if (!novaOcasiao && estagio <= estagioAnterior) return null;
            if (dataAnterior > referencia) referencia = dataAnterior;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{estagio}|{referencia:yyyy-MM-dd}");
    }

    /// <summary>Verdadeiro = enfileirado; falso = nada a enviar; nulo = fila cheia (marca desfeita).</summary>
    private async Task<bool?> EnviarContaAsync(Guid assinanteId, TipoEmailConta tipo, DateOnly referencia, Acesso acesso,
        CancellationToken cancellationToken)
    {
        var conta = await db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => new { a.ASS_NOME, a.ASS_ULTIMO_AVISO })
            .FirstOrDefaultAsync(cancellationToken);
        if (conta is null || NovaMarca(conta.ASS_ULTIMO_AVISO, tipo, referencia) is not { } marca) return false;

        var usuario = await db.Users.AsNoTracking()
            .Where(u => u.AssinanteId == assinanteId && u.Ativo && u.EmailConfirmed && u.Email != null)
            .OrderBy(u => u.CreatedAt)
            .Select(u => new { u.Id, u.Email })
            .FirstOrDefaultAsync(cancellationToken);
        if (usuario is null) return false;

        // Mesma regra das respostas da API: a data mostrada nunca é anterior a hoje
        var hoje = DateOnly.FromDateTime(Relogio.GetLocalNow().DateTime);
        var data = acesso.Ate is { } ate && ate > hoje ? ate : hoje;

        var primeiroNome = conta.ASS_NOME.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "você";
        // Montado antes de marcar: um erro no modelo não pode consumir o aviso
        var email = modelos.Montar(tipo, new Dictionary<string, string>
        {
            ["PrimeiroNome"] = primeiroNome,
            ["Email"] = usuario.Email!,
            ["Data"] = data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
        });

        // Condicional: se outra rodada marcou primeiro, nada sai
        var anterior = conta.ASS_ULTIMO_AVISO;
        if (await db.Assinantes.Where(a => a.Id == assinanteId && a.ASS_ULTIMO_AVISO == anterior)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.ASS_ULTIMO_AVISO, marca), cancellationToken) == 0)
            return false;

        if (fila.Enfileirar(new EmailMensagem(usuario.Email!, conta.ASS_NOME, email.Assunto, email.Html, email.Texto, tipo.ToString(),
                usuario.Id)))
            return true;

        await db.Assinantes.Where(a => a.Id == assinanteId && a.ASS_ULTIMO_AVISO == marca)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ASS_ULTIMO_AVISO, anterior), CancellationToken.None);
        return null;
    }
}
