using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Models.Fotografo;
using AgendaFotografo.WebApi.Services.Escalas;
using AgendaFotografo.WebApi.Services.Planos;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Candidaturas;

/// <summary>
/// Vagas de candidatura visíveis para a conta logada (plano 25). O vínculo por documento vem só de
/// <see cref="EscalaFotografoConsultas.MembrosVinculadosAsync"/> (nenhuma regra de documento aqui). A vaga é visível quando existe membro vinculado
/// ATIVO do dono, a candidatura está aberta, o evento não está cancelado e é depois de hoje (some no dia do evento), o prazo está vazio ou é de hoje em diante,
/// "toda a equipe" = membro com função Fotógrafo / "só grupos" = membro num grupo ATIVO liberado no evento, e o dono tem o módulo Candidaturas
/// (<see cref="ModulosAcesso.AssinantesComModulo"/>) e não está bloqueado por falta de pagamento (plano 35, <see cref="AcessoConta"/>; as
/// candidaturas ficam guardadas e voltam quando ele pagar). Tudo do banco. Nunca loga documento, nome ou telefone.
/// </summary>
public class VagaConsultas(EscalaFotografoConsultas escala, ModulosAcesso modulosAcesso, AcessoConta acessoConta, EfDbContext db)
{
    private readonly EscalaFotografoConsultas _escala = escala;
    private readonly ModulosAcesso _modulosAcesso = modulosAcesso;
    private readonly AcessoConta _acessoConta = acessoConta;
    private readonly EfDbContext _db = db;

    /// <summary>Uma vaga visível: o evento e o membro vinculado (o de menor Id, quando há mais de um do mesmo dono).</summary>
    public sealed class VagaVisivel
    {
        public Guid EventoId { get; set; }
        public Guid AssinanteId { get; set; }
        public Guid MembroId { get; set; }
    }

    public static DateOnly Hoje() => DateOnly.FromDateTime(DateTime.Now);

    private async Task<IQueryable<VagaVisivel>?> VisiveisAsync(CancellationToken cancellationToken)
    {
        var membros = await _escala.MembrosVinculadosAsync(cancellationToken);
        if (membros is null) return null;

        var hoje = Hoje();
        var donos = _modulosAcesso.AssinantesComModulo(ModuloPlano.Candidaturas);

        // Plano 35: uma leitura só para todos os donos ligados à conta
        List<Guid> bloqueados = [];
        if (_acessoConta.RegraAtiva)
        {
            var ligados = await membros.Where(m => m.MEM_ATIVO).Select(m => m.MEM_ASSINANTE_ID).Distinct().ToListAsync(cancellationToken);
            bloqueados = [.. (await _acessoConta.ObterVariasAsync(ligados, cancellationToken))
                .Where(x => x.Value.Bloqueado).Select(x => x.Key)];
        }

        return from m in membros
               where m.MEM_ATIVO
               join e in _db.Eventos.AsNoTracking() on m.MEM_ASSINANTE_ID equals e.EVE_ASSINANTE_ID
               where e.EVE_CANDIDATURA_ABERTA
                     && e.EVE_STATUS != StatusEvento.Cancelado
                     && e.EVE_DATA > hoje
                     && (e.EVE_CANDIDATURA_PRAZO == null || e.EVE_CANDIDATURA_PRAZO >= hoje)
                     && donos.Contains(e.EVE_ASSINANTE_ID)
                     && !bloqueados.Contains(e.EVE_ASSINANTE_ID)
                     && ((!e.EVE_CANDIDATURA_SO_GRUPOS && m.MEM_FUNCAO == FuncaoMembro.Fotografo)
                         || (e.EVE_CANDIDATURA_SO_GRUPOS
                             && _db.EventoGrupos.Any(eg => eg.EXG_EVENTO_ID == e.Id && eg.EXG_ASSINANTE_ID == e.EVE_ASSINANTE_ID
                                 && _db.Grupos.Any(g => g.Id == eg.EXG_GRUPO_ID && g.GRU_ASSINANTE_ID == e.EVE_ASSINANTE_ID && g.GRU_ATIVO)
                                 && _db.GrupoMembros.Any(gm => gm.GXM_GRUPO_ID == eg.EXG_GRUPO_ID && gm.GXM_MEMBRO_ID == m.Id))))
               select new VagaVisivel { EventoId = e.Id, AssinanteId = e.EVE_ASSINANTE_ID, MembroId = m.Id };
    }

    /// <summary>Vaga visível do evento (membro vinculado a usar na candidatura), ou nulo. Não distingue "não existe" de "sem vínculo".</summary>
    public async Task<VagaVisivel?> ObterVisivelAsync(Guid eventoId, CancellationToken cancellationToken)
    {
        var query = await VisiveisAsync(cancellationToken);
        if (query is null) return null;

        var linhas = await query.Where(x => x.EventoId == eventoId).OrderBy(x => x.MembroId).Take(1).ToListAsync(cancellationToken);
        return linhas.Count == 0 ? null : linhas[0];
    }

    public async Task<List<VagaItem>> ListarAsync(CancellationToken cancellationToken)
    {
        var query = await VisiveisAsync(cancellationToken);
        if (query is null) return [];

        var ids = await query.Select(x => x.EventoId).Distinct().ToListAsync(cancellationToken);
        return await MontarAsync(ids, cancellationToken);
    }

    /// <summary>Detalhe (lista branca) da vaga visível, ou nulo.</summary>
    public async Task<VagaEventoModel?> ObterAsync(Guid eventoId, CancellationToken cancellationToken)
    {
        var visivel = await ObterVisivelAsync(eventoId, cancellationToken);
        if (visivel is null) return null;

        var item = (await MontarAsync([eventoId], cancellationToken)).FirstOrDefault();
        if (item is null) return null;

        var dados = await _db.Eventos.AsNoTracking().Where(e => e.Id == eventoId)
            .Select(e => new
            {
                e.EVE_INFORMACOES,
                TemFlyer = _db.EventoArquivos.Any(a => a.EVA_EVENTO_ID == e.Id && a.EVA_ASSINANTE_ID == e.EVE_ASSINANTE_ID
                                                       && a.EVA_TIPO == TipoArquivoEvento.Flyer)
            })
            .FirstAsync(cancellationToken);

        return new VagaEventoModel
        {
            EventoId = item.EventoId, EVE_NOME = item.EVE_NOME, EVE_DATA = item.EVE_DATA, EVE_HORA = item.EVE_HORA,
            EVE_CIDADE = item.EVE_CIDADE, EVE_LOCAL = item.EVE_LOCAL, TipoEventoNome = item.TipoEventoNome,
            CoordenadorNome = item.CoordenadorNome, EVE_CANDIDATURA_PRAZO = item.EVE_CANDIDATURA_PRAZO,
            EVE_CANDIDATURA_VAGAS = item.EVE_CANDIDATURA_VAGAS, MinhaCandidatura = item.MinhaCandidatura, Escalado = item.Escalado,
            EVE_INFORMACOES = dados.EVE_INFORMACOES,
            TemFlyer = dados.TemFlyer
        };
    }

    /// <summary>
    /// Candidatura e escala da conta nos eventos informados, olhando TODOS os membros vinculados (inclusive inativos): quem já está escalado
    /// ou já se candidatou não se candidata de novo.
    /// </summary>
    public async Task<(Dictionary<Guid, StatusCandidatura> Candidaturas, HashSet<Guid> Escalados)> SituacaoAsync(
        IReadOnlyCollection<Guid> eventoIds, CancellationToken cancellationToken)
    {
        var membros = await _escala.MembrosVinculadosAsync(cancellationToken);
        if (membros is null || eventoIds.Count == 0) return ([], []);

        var membroIds = membros.Select(m => m.Id);
        var candidaturas = await _db.EventoCandidaturas.AsNoTracking()
            .Where(c => eventoIds.Contains(c.ECA_EVENTO_ID) && membroIds.Contains(c.ECA_MEMBRO_ID))
            .Select(c => new { c.ECA_EVENTO_ID, c.ECA_STATUS, c.Evento!.EVE_DATA })
            .ToListAsync(cancellationToken);
        var hoje = Hoje();
        var escalados = await _db.EventoMembros.AsNoTracking()
            .Where(x => eventoIds.Contains(x.EVM_EVENTO_ID) && membroIds.Contains(x.EVM_MEMBRO_ID))
            .Select(x => x.EVM_EVENTO_ID)
            .ToListAsync(cancellationToken);

        // Mais de uma candidatura no mesmo evento (membros duplicados): vale a mais favorável (Aprovada, depois Aguardando, depois Recusada)
        var mapa = candidaturas.GroupBy(c => c.ECA_EVENTO_ID)
            .ToDictionary(g => g.Key, g => g.Select(c => CandidaturaRegras.Efetivo(c.ECA_STATUS, c.EVE_DATA, hoje))
                .OrderBy(s => s == StatusCandidatura.Aprovada ? 0 : s == StatusCandidatura.Aguardando ? 1 : 2).First());
        return (mapa, [.. escalados]);
    }

    /// <summary>Candidaturas (rastreadas) da conta no evento, por todos os membros vinculados.</summary>
    public async Task<List<Domain.Entities.EventoCandidatura>> CandidaturasDaContaAsync(Guid eventoId, CancellationToken cancellationToken)
    {
        var membros = await _escala.MembrosVinculadosAsync(cancellationToken);
        if (membros is null) return [];

        var membroIds = membros.Select(m => m.Id);
        return await _db.EventoCandidaturas.Include(c => c.Evento)
            .Where(c => c.ECA_EVENTO_ID == eventoId && membroIds.Contains(c.ECA_MEMBRO_ID))
            .ToListAsync(cancellationToken);
    }

    private async Task<List<VagaItem>> MontarAsync(List<Guid> eventoIds, CancellationToken cancellationToken)
    {
        if (eventoIds.Count == 0) return [];

        var itens = await _db.Eventos.AsNoTracking()
            .Where(e => eventoIds.Contains(e.Id))
            .OrderBy(e => e.EVE_DATA).ThenBy(e => e.EVE_HORA == null).ThenBy(e => e.EVE_HORA).ThenBy(e => e.EVE_NOME).ThenBy(e => e.Id)
            .Select(e => new VagaItem
            {
                EventoId = e.Id,
                EVE_NOME = e.EVE_NOME,
                EVE_DATA = e.EVE_DATA,
                EVE_HORA = e.EVE_HORA,
                EVE_CIDADE = e.EVE_CIDADE,
                EVE_LOCAL = e.EVE_LOCAL,
                TipoEventoNome = e.TipoEvento!.TPE_NOME,
                CoordenadorNome = e.Assinante!.ASS_NOME,
                EVE_CANDIDATURA_PRAZO = e.EVE_CANDIDATURA_PRAZO,
                EVE_CANDIDATURA_VAGAS = e.EVE_CANDIDATURA_VAGAS
            })
            .ToListAsync(cancellationToken);

        var (candidaturas, escalados) = await SituacaoAsync(eventoIds, cancellationToken);
        foreach (var item in itens)
        {
            item.MinhaCandidatura = candidaturas.TryGetValue(item.EventoId, out var status) ? status : null;
            item.Escalado = escalados.Contains(item.EventoId);
        }
        return itens;
    }
}
