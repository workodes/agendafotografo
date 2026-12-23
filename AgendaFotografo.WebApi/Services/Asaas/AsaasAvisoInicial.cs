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
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
