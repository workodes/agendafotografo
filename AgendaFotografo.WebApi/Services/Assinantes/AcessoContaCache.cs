using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace AgendaFotografo.WebApi.Services.Assinantes;

/// <summary>
/// Cache em memória (30 s) dos dados de acesso de cada conta (plano 35). Guarda o que foi lido do banco, nunca o veredito, para a virada do
/// dia valer na hora. Quem muda plano, teste ou assinatura chama <see cref="Invalidar"/> (ou <see cref="InvalidarTodas"/>) depois do commit.
/// Como no <c>VitrineCache</c>, a chave leva gerações: uma carga que começou antes da invalidação grava numa chave que ninguém lê mais.
/// Em memória: uma só instância da API.
/// </summary>
public class AcessoContaCache(IMemoryCache cache)
{
    public static readonly TimeSpan Duracao = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<Guid, long> _geracoes = new();
    private long _geracaoGeral;

    /// <summary>Devolve o que está no cache ou carrega. Nulo (conta inexistente) e falha da carga não são guardados.</summary>
    public async Task<DadosAcesso?> ObterAsync(Guid assinanteId, Func<Task<DadosAcesso?>> carregar)
    {
        // As gerações são lidas antes da carga
        var chave = $"acesso-conta:{assinanteId}:{Interlocked.Read(ref _geracaoGeral)}:{_geracoes.GetValueOrDefault(assinanteId)}";
        if (cache.TryGetValue(chave, out DadosAcesso? existente) && existente is not null)
            return existente;

        var dados = await carregar();
        if (dados is not null) cache.Set(chave, dados, Duracao);
        return dados;
    }

    public void Invalidar(Guid assinanteId) => _geracoes.AddOrUpdate(assinanteId, 1, (_, atual) => atual + 1);

    public void InvalidarTodas() => Interlocked.Increment(ref _geracaoGeral);
}
