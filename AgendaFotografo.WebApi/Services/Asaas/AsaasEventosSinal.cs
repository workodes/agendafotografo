using System.Threading.Channels;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>
/// Campainha do processamento dos avisos do Asaas (plano 34), singleton: o endpoint chama <see cref="Acordar"/> depois de gravar um aviso, e o
/// processador em segundo plano espera em <see cref="EsperarAsync"/>. Vários toques antes da espera viram um só; o que está pendente fica no
/// banco, então o sinal pode se perder num reinício sem perder aviso.
/// </summary>
public class AsaasEventosSinal
{
    private readonly Channel<bool> _canal = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Acordar() => _canal.Writer.TryWrite(true);

    /// <summary>Espera um toque por até <paramref name="limite"/>. Devolve <c>true</c> se foi acordado e <c>false</c> se o tempo passou.</summary>
    public async Task<bool> EsperarAsync(TimeSpan limite, CancellationToken cancellationToken)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        prazo.CancelAfter(limite);
        try
        {
            return await _canal.Reader.ReadAsync(prazo.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
