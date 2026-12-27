using AgendaFotografo.CrossCutting.Services.Asaas;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>Na subida, loga o estado do pagamento pelo Asaas (sem valores da configuração). Não chama o Asaas e nunca impede a API de subir.</summary>
public class AsaasAvisoInicial(AsaasSettings settings, ILogger<AsaasAvisoInicial> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!settings.Ligado)
            logger.LogInformation("Asaas não configurado; pagamento desligado.");
        else if (settings.ProblemaConfiguracao is { } problema)
            logger.LogWarning("Configuração do Asaas inválida: {Motivo}", problema);
        else
            logger.LogInformation("Asaas ligado. Ambiente={Ambiente}", settings.Ambiente);

        // Endpoint dos avisos (plano 34): só interessa com o pagamento ligado
        if (settings.Ambiente is not null)
        {
            if (settings.ProblemaWebhookToken is { } problemaToken)
                logger.LogWarning("Avisos do Asaas desligados: {Motivo}", problemaToken);
            else if (!settings.WebhookLigado)
                logger.LogInformation("Token dos avisos do Asaas não configurado; endpoint dos avisos desligado.");
            else
                logger.LogInformation("Avisos do Asaas ligados.");
        }

        // Bloqueio por falta de pagamento (plano 35)
        if (!settings.BloqueioLigado)
            logger.LogInformation("Bloqueio por falta de pagamento desligado.");
        else if (settings.Ambiente is null)
            logger.LogWarning("Bloqueio por falta de pagamento configurado, mas sem efeito: o pagamento está desligado ou inválido.");
        else
            logger.LogInformation("Bloqueio por falta de pagamento ligado.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
