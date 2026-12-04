using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Models.Planos;
using Microsoft.Extensions.Caching.Memory;

namespace AgendaFotografo.WebApi.Services.Planos;

/// <summary>
/// Entrada interna da vitrine (plano 27): o item público mais o tipo do plano. O <see cref="Tipo"/> existe só aqui, nunca vai ao JSON
/// da vitrine anônima (<see cref="PlanoVitrineItem"/> não muda); serve para a lista do upgrade do Gratuito (só Individuais).
/// </summary>
public sealed record VitrineEntrada(PlanoVitrineItem Item, TipoPlano Tipo);

/// <summary>
/// Cache em memória (60 s) da vitrine pública de planos (plano 26; molde: <see cref="PlanoModulosCache"/>). Uma entrada só, com a lista
/// inteira já montada pelo <see cref="VitrineConsulta"/> (com o tipo de cada plano, <see cref="VitrineEntrada"/>). Quem muda planos (<c>Plano/Criar</c>, <c>Atualizar</c>, <c>Inativar</c>,
/// <c>Ativar</c> e <c>Excluir</c>) chama <see cref="Invalidar"/> depois do commit. O cadastro nunca lê daqui: confere o plano no banco. Em
/// memória: uma só instância da API.
/// <para>
/// A chave leva uma geração, incrementada por <see cref="Invalidar"/>. Assim, uma carga que começou antes do <see cref="Invalidar"/> e
/// terminou depois grava na chave da geração antiga, que ninguém lê mais (expira sozinha), e a lista antiga não volta para a vitrine.
/// </para>
/// </summary>
public class VitrineCache(IMemoryCache cache)
{
    public static readonly TimeSpan Duracao = TimeSpan.FromSeconds(60);
    private const string Prefixo = "plano-vitrine:";

    private long _geracao;

    /// <summary>Devolve o que está no cache ou carrega e guarda (lista vazia também é guardada).</summary>
    public async Task<IReadOnlyList<VitrineEntrada>> ObterAsync(Func<Task<IReadOnlyList<VitrineEntrada>>> carregar)
    {
        // A geração é lida antes da carga: se houver Invalidar durante a carga, a gravação cai na chave antiga.
        var chave = Chave(Interlocked.Read(ref _geracao));
        if (cache.TryGetValue(chave, out IReadOnlyList<VitrineEntrada>? existente) && existente is not null)
            return existente;

        var lista = await carregar();
        cache.Set(chave, lista, Duracao);
        return lista;
    }

    public void Invalidar()
    {
        var anterior = Interlocked.Increment(ref _geracao) - 1;
        cache.Remove(Chave(anterior));
    }

    private static string Chave(long geracao) => Prefixo + geracao;
}
