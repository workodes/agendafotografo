using System.Collections.Concurrent;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>
/// Uma trava por conta, em memória (singleton; há uma só instância da API), para clique duplo, duas abas e o salvar do Admin não criarem nem
/// atualizarem o mesmo cliente do Asaas ao mesmo tempo (plano 32). As travas não são removidas: no máximo uma por conta que usou o pagamento.
/// </summary>
public class AsaasTravas
{
    /// <summary>Espera máxima pela trava.</summary>
    public TimeSpan EsperaMaxima { get; init; } = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _travas = new();

    /// <summary>Devolve o liberador (usar com <c>using</c>) ou nulo se a espera esgotou.</summary>
    public async Task<IDisposable?> EntrarAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        var trava = _travas.GetOrAdd(assinanteId, _ => new SemaphoreSlim(1, 1));
        return await trava.WaitAsync(EsperaMaxima, cancellationToken) ? new Liberador(trava) : null;
    }

    private sealed class Liberador(SemaphoreSlim trava) : IDisposable
    {
        private int _liberada;

        // Pode ser chamado mais de uma vez (quem solta antes do fim do using, plano 37)
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _liberada, 1) == 0) trava.Release();
        }
    }
}
