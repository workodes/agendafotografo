using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Models.Planos;
using Microsoft.EntityFrameworkCore;
using TesteGratisRegra = AgendaFotografo.WebApi.Services.Assinantes.TesteGratis;

namespace AgendaFotografo.WebApi.Services.Planos;

/// <summary>
/// Monta a vitrine pública de planos (plano 26): só planos ativos e com <c>PLA_MOSTRAR_LANDING</c>, na ordem <c>PLA_ORDEM</c>, <c>PLA_NOME</c>,
/// <c>Id</c>, com a lista branca de <see cref="PlanoVitrineItem"/>. Passa pelo <see cref="VitrineCache"/> (60 s). Sem log por chamada.
/// </summary>
public class VitrineConsulta(EfDbContext db, VitrineCache cache, IConfiguration configuration)
{
    private readonly EfDbContext _db = db;
    private readonly VitrineCache _cache = cache;
    private readonly IConfiguration _configuration = configuration;

    /// <summary>Vitrine pública (a lista branca de sempre; o tipo do plano não sai).</summary>
    public async Task<IReadOnlyList<PlanoVitrineItem>> ListarAsync(CancellationToken cancellationToken)
        => [.. (await _cache.ObterAsync(() => CarregarAsync(cancellationToken))).Select(e => e.Item)];

    /// <summary>
    /// Lista do upgrade do Gratuito (plano 27): só planos Individuais e que não sejam o Gratuito, na mesma ordem e com o mesmo cache e a mesma
    /// invalidação da vitrine. Serve só para exibir: quem troca de plano (<c>UpgradePlano/Trocar</c>) reconfere tudo no banco.
    /// </summary>
    public async Task<IReadOnlyList<PlanoVitrineItem>> ListarIndividuaisAsync(CancellationToken cancellationToken)
        => [.. (await _cache.ObterAsync(() => CarregarAsync(cancellationToken)))
            .Where(e => e.Tipo == TipoPlano.Individual && !e.Item.Gratuito)
            .Select(e => e.Item)];

    private async Task<IReadOnlyList<VitrineEntrada>> CarregarAsync(CancellationToken cancellationToken)
    {
        var planos = await _db.Planos.AsNoTracking()
            .Where(p => p.PLA_ATIVO && p.PLA_MOSTRAR_LANDING)
            .OrderBy(p => p.PLA_ORDEM).ThenBy(p => p.PLA_NOME).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.PLA_NOME, p.PLA_DESCRICAO, p.PLA_VALOR, p.PLA_RECORRENCIA, p.PLA_DESTAQUE, p.PLA_TIPO })
            .ToListAsync(cancellationToken);
        if (planos.Count == 0) return [];

        var ids = planos.Select(p => p.Id).ToList();
        var modulos = await _db.PlanoModulos.AsNoTracking()
            .Where(m => ids.Contains(m.PLM_PLANO_ID))
            .Select(m => new { m.PLM_PLANO_ID, m.PLM_MODULO, m.PLM_TEXTO_LANDING })
            .ToListAsync(cancellationToken);
        var porPlano = modulos.ToLookup(m => m.PLM_PLANO_ID);

        var diasGratis = TesteGratisRegra.ObterDiasGratis(_configuration);

        return [.. planos.Select(p =>
        {
            var gratuito = p.Id == PlanosPadrao.GratuitoId;
            IReadOnlyList<string> itens = gratuito
                ? [.. PlanosPadrao.ItensVitrineGratuito]
                : [p.PLA_TIPO == TipoPlano.Individual ? PlanosPadrao.TextoBaseVitrineIndividual : PlanosPadrao.TextoBaseVitrine, .. porPlano[p.Id]
                    .Where(m => ModulosCatalogo.Existe(m.PLM_MODULO)) // valor reservado (ex.: 3) não libera nada e não aparece
                    // Plano 30: módulo só de Organizador não aparece no cartão do plano Individual (linha antiga no banco, sem efeito)
                    .Where(m => p.PLA_TIPO != TipoPlano.Individual || !ModulosCatalogo.SoOrganizador.Contains(m.PLM_MODULO))
                    .OrderBy(m => (int)m.PLM_MODULO)
                    .Select(m => string.IsNullOrWhiteSpace(m.PLM_TEXTO_LANDING) ? ModulosCatalogo.Nome(m.PLM_MODULO) : m.PLM_TEXTO_LANDING.Trim())];

            var item = new PlanoVitrineItem
            {
                Id = p.Id,
                PLA_NOME = p.PLA_NOME,
                PLA_DESCRICAO = p.PLA_DESCRICAO,
                PLA_VALOR = p.PLA_VALOR,
                PLA_RECORRENCIA = p.PLA_RECORRENCIA,
                PLA_DESTAQUE = p.PLA_DESTAQUE,
                Gratuito = gratuito,
                Padrao = p.Id == PlanosPadrao.CoordenadorCompletoId,
                DiasGratis = TesteGratisRegra.PlanoTemTeste(p.Id, p.PLA_VALOR) ? diasGratis : null,
                Itens = itens
            };
            return new VitrineEntrada(item, p.PLA_TIPO);
        })];
    }
}
