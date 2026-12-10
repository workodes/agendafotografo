using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.WebApi.Models.Atividade;
using AgendaFotografo.WebApi.Models.Fotografo;
using AgendaFotografo.WebApi.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Escalas;

/// <summary>
/// ÚNICO lugar da regra do vínculo por documento de fotógrafo ou coordenador (plano 23) com os eventos de outros coordenadores. O vínculo é vivo
/// (calculado a cada leitura, nada é copiado): parte do documento da conta (CPF de 11 ou CNPJ de 14 dígitos, lido do banco pelo
/// <see cref="FotografoEscopo"/>; nulo ou de outro tamanho = nenhum evento) e só vale para membros com o MESMO <c>MEM_CPF</c> (CPF com CPF,
/// CNPJ com CNPJ) de OUTRO assinante, do tipo Coordenador e ativo, com membro, escala e evento do MESMO assinante.
/// <c>MEM_ATIVO</c> não interfere. Removido da escala, evento excluído, documento trocado/apagado ou coordenador bloqueado = some.
/// Nunca loga o documento.
/// </summary>
public class EscalaFotografoConsultas(
    IBaseRepository<EventoMembro> repEventoMembro,
    IBaseRepository<Membro> repMembro,
    IBaseRepository<EventoCandidatura> repEventoCandidatura,
    IBaseRepository<Assinante> repAssinante,
    FotografoEscopo fotografoEscopo)
{
    private readonly IBaseRepository<EventoMembro> _repEventoMembro = repEventoMembro;
    private readonly IBaseRepository<Membro> _repMembro = repMembro;
    private readonly IBaseRepository<EventoCandidatura> _repEventoCandidatura = repEventoCandidatura;
    private readonly IBaseRepository<Assinante> _repAssinante = repAssinante;
    private readonly FotografoEscopo _fotografoEscopo = fotografoEscopo;

    /// <summary>
    /// Membros vinculados à conta logada (plano 25 reaproveita a regra do plano 23): mesmo documento (<c>MEM_CPF</c>), de OUTRO assinante,
    /// do tipo Coordenador e ativo. Não filtra <c>MEM_ATIVO</c> (quem precisa disso filtra). Nulo quando a conta não tem documento de 11 (CPF)
    /// ou 14 (CNPJ) dígitos. Predicado único: também é a base de <see cref="ConsultarAsync"/>.
    /// </summary>
    public async Task<IQueryable<Membro>?> MembrosVinculadosAsync(CancellationToken cancellationToken)
    {
        var conta = await _fotografoEscopo.ObterContaEscalaAsync(cancellationToken);
        var cpf = conta.Cpf;
        // O documento do banco já entrou validado (CPF/CNPJ); aqui só o portão de tamanho e dígitos, sem revalidar os verificadores
        if (string.IsNullOrEmpty(cpf) || cpf.Length is not (11 or 14) || !cpf.All(char.IsAsciiDigit)) return null;

        var contaId = conta.AssinanteId;
        return _repMembro.SelectContext().AsNoTracking()
            .Where(m => m.MEM_CPF == cpf
                        && m.MEM_ASSINANTE_ID != contaId
                        && m.Assinante!.ASS_TIPO == TipoAssinante.Coordenador
                        && m.Assinante.ASS_ATIVO);
    }

    /// <summary>
    /// Plano 29 (Dashboard de uso no Admin): atribui cada candidatura à CONTA candidata, que não é gravada na candidatura (só o membro).
    /// Mesmo predicado de <see cref="MembrosVinculadosAsync"/>, visto do lado da conta em vez do lado do membro: a conta tem documento de
    /// 11 (CPF) ou 14 (CNPJ) dígitos e o membro tem o MESMO <c>MEM_CPF</c> (a igualdade já garante CPF com CPF e CNPJ com CNPJ), a conta é de
    /// OUTRO assinante que o do membro, e o assinante dono do membro é Coordenador e ativo. <c>MEM_ATIVO</c> não interfere. Soma só a
    /// consistência de tenant da candidatura (dono da candidatura = dono do membro). Não depende da conta logada (quem chama é o Admin) e a
    /// consulta é montada no banco, sem materializar nada. O documento só entra no JOIN e nunca é projetado nem logado.
    /// </summary>
    public IQueryable<CandidaturaConta> CandidaturasPorConta()
    {
        var candidaturas = _repEventoCandidatura.SelectContext().AsNoTracking();
        var contas = _repAssinante.SelectContext().AsNoTracking()
            .Where(a => a.ASS_CPF_CNPJ != null && (a.ASS_CPF_CNPJ.Length == 11 || a.ASS_CPF_CNPJ.Length == 14));

        return from c in candidaturas
               join conta in contas on c.Membro!.MEM_CPF equals conta.ASS_CPF_CNPJ
               where c.ECA_ASSINANTE_ID == c.Membro!.MEM_ASSINANTE_ID
                     && conta.Id != c.Membro.MEM_ASSINANTE_ID
                     && c.Membro.Assinante!.ASS_TIPO == TipoAssinante.Coordenador
                     && c.Membro.Assinante.ASS_ATIVO
               select new CandidaturaConta
               {
                   ContaId = conta.Id,
                   CandidaturaId = c.Id,
                   EventoId = c.ECA_EVENTO_ID,
                   CreatedAt = c.CreatedAt
               };
    }

    /// <summary>Linhas de escala vinculadas ao fotógrafo logado; nulo quando a conta não tem documento de 11 (CPF) ou 14 (CNPJ) dígitos.</summary>
    private async Task<IQueryable<EventoMembro>?> ConsultarAsync(CancellationToken cancellationToken)
    {
        var membros = await MembrosVinculadosAsync(cancellationToken);
        if (membros is null) return null;

        var membroIds = membros.Select(m => m.Id);
        return _repEventoMembro.SelectContext().AsNoTracking()
            .Where(x => membroIds.Contains(x.EVM_MEMBRO_ID)
                        && x.EVM_ASSINANTE_ID == x.Membro!.MEM_ASSINANTE_ID
                        && x.Evento!.EVE_ASSINANTE_ID == x.Membro.MEM_ASSINANTE_ID);
    }

    /// <summary>Eventos do período (inclusivo), cada um uma vez, na ordem: data, cancelados por último, hora (nula por último), nome e Id.</summary>
    public async Task<List<EscalaItem>> ListarAsync(DateOnly de, DateOnly ate, CancellationToken cancellationToken)
    {
        var query = await ConsultarAsync(cancellationToken);
        if (query is null) return [];

        var linhas = await query
            .Where(x => x.Evento!.EVE_DATA >= de && x.Evento.EVE_DATA <= ate)
            .OrderBy(x => x.Evento!.EVE_DATA).ThenBy(x => x.Evento!.EVE_STATUS == StatusEvento.Cancelado)
            .ThenBy(x => x.Evento!.EVE_HORA == null).ThenBy(x => x.Evento!.EVE_HORA)
            .ThenBy(x => x.Evento!.EVE_NOME).ThenBy(x => x.EVM_EVENTO_ID).ThenBy(x => x.Id)
            .Select(x => new EscalaItem
            {
                EventoId = x.EVM_EVENTO_ID,
                EVE_NOME = x.Evento!.EVE_NOME,
                EVE_DATA = x.Evento.EVE_DATA,
                EVE_HORA = x.Evento.EVE_HORA,
                EVE_CIDADE = x.Evento.EVE_CIDADE,
                EVE_LOCAL = x.Evento.EVE_LOCAL,
                Cancelado = x.Evento.EVE_STATUS == StatusEvento.Cancelado,
                EVM_POSICAO = x.EVM_POSICAO,
                CoordenadorNome = x.Membro!.Assinante!.ASS_NOME
            })
            .ToListAsync(cancellationToken);

        // O mesmo documento em dois membros do mesmo coordenador não duplica o evento (a ordem acima já é estável)
        return [.. linhas.DistinctBy(x => x.EventoId)];
    }

    /// <summary>Evento vinculado (lista branca) ou nulo, sem distinguir "não existe" de "sem vínculo".</summary>
    public async Task<EscalaEventoModel?> ObterAsync(Guid eventoId, CancellationToken cancellationToken)
    {
        var query = await ConsultarAsync(cancellationToken);
        if (query is null) return null;

        var linhas = await query
            .Where(x => x.EVM_EVENTO_ID == eventoId)
            .OrderBy(x => x.Id)
            .Select(x => new EscalaEventoModel
            {
                EventoId = x.EVM_EVENTO_ID,
                EVE_NOME = x.Evento!.EVE_NOME,
                EVE_DATA = x.Evento.EVE_DATA,
                EVE_HORA = x.Evento.EVE_HORA,
                EVE_CIDADE = x.Evento.EVE_CIDADE,
                EVE_LOCAL = x.Evento.EVE_LOCAL,
                Cancelado = x.Evento.EVE_STATUS == StatusEvento.Cancelado,
                EVE_LARGADA_LOCAL = x.Evento.EVE_LARGADA_LOCAL,
                EVE_LARGADA_LINK = x.Evento.EVE_LARGADA_LINK,
                EVE_CHEGADA_LOCAL = x.Evento.EVE_CHEGADA_LOCAL,
                EVE_CHEGADA_LINK = x.Evento.EVE_CHEGADA_LINK,
                EVE_INFORMACOES = x.Evento.EVE_INFORMACOES,
                EVE_ROTA_LINK_MAPS = x.Evento.EVE_ROTA_LINK_MAPS,
                EVE_ROTA_LINK_STRAVA = x.Evento.EVE_ROTA_LINK_STRAVA,
                EVE_LINK_FOTOS = x.Evento.EVE_LINK_FOTOS,
                EVE_OBSERVACOES_EQUIPE = x.Evento.EVE_OBSERVACOES_EQUIPE,
                // Do organizador, só nome e telefone (26/11/2026), e só se for do mesmo assinante dono do evento (LEFT JOIN, sem N+1)
                OrganizadorNome = x.Evento.Organizador != null && x.Evento.Organizador.ORG_ASSINANTE_ID == x.Evento.EVE_ASSINANTE_ID
                    ? x.Evento.Organizador.ORG_NOME : null,
                OrganizadorTelefone = x.Evento.Organizador != null && x.Evento.Organizador.ORG_ASSINANTE_ID == x.Evento.EVE_ASSINANTE_ID
                    ? x.Evento.Organizador.ORG_TELEFONE : null,
                EVM_POSICAO = x.EVM_POSICAO,
                CoordenadorNome = x.Membro!.Assinante!.ASS_NOME
            })
            .Take(1)
            .ToListAsync(cancellationToken);
        return linhas.FirstOrDefault();
    }

    /// <summary>Id do coordenador (assinante dono do evento) quando a conta logada tem vínculo com o evento; senão nulo.</summary>
    public async Task<Guid?> ObterCoordenadorIdAsync(Guid eventoId, CancellationToken cancellationToken)
    {
        var query = await ConsultarAsync(cancellationToken);
        if (query is null) return null;

        var ids = await query.Where(x => x.EVM_EVENTO_ID == eventoId)
            .Select(x => x.EVM_ASSINANTE_ID).Take(1).ToListAsync(cancellationToken);
        return ids.Count == 0 ? null : ids[0];
    }
}
