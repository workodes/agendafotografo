using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.WebApi.Models;
using AgendaFotografo.WebApi.Models.Atividade;
using AgendaFotografo.WebApi.Services.Escalas;
using AgendaFotografo.WebApi.Services.TiposEvento;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Atividade;

/// <summary>
/// "Uso das contas" do Admin (plano 29): mede se cada conta USA a plataforma só pelo que ela FEZ (criou ou editou algo), lendo o
/// <c>CreatedAt</c>/<c>UpdatedAt</c> que o <c>AuditableEntitiesInterceptor</c> já grava. Só leitura (<c>AsNoTracking</c>), agregada no banco
/// (por fonte, até 3 consultas: última criação/edição por conta e as quantidades por conta e dia, de criações e de edições, na janela), com projeção só de ids,
/// assinante e datas (e, na ficha, o nome do evento). Nunca lê <c>Lancamento</c>, <c>GastoFixo</c>, <c>EventoPessoal</c>, <c>LastLogin</c> nem
/// tabelas do Identity, e nunca projeta nem loga documento, e-mail ou nome. "Hoje" é sempre parâmetro (<c>DateTime.Now</c> do chamador, C7).
/// <para>
/// Regras (C1 a C5 do plano): criação = <c>CreatedAt</c>; edição = <c>UpdatedAt</c> mais de <see cref="ToleranciaEdicaoSegundos"/> depois do
/// <c>CreatedAt</c> (cobre fluxos que salvam duas vezes na mesma transação). Cada registro guarda só a ÚLTIMA edição e exclusões não deixam
/// rastro (limite conhecido). A conta Gratuito (<c>ASS_TIPO = 2</c>) só tem como ação a candidatura (<see cref="TipoAtividade.CandidaturaFeita"/>,
/// atribuída à conta por <see cref="EscalaFotografoConsultas.CandidaturasPorConta"/>) e nunca recebe selo.
/// </para>
/// </summary>
public class AtividadeConsultas(
    IBaseRepository<Assinante> repAssinante,
    IBaseRepository<Evento> repEvento,
    IBaseRepository<EventoMembro> repEventoMembro,
    IBaseRepository<EventoPendencia> repEventoPendencia,
    IBaseRepository<EventoArquivo> repEventoArquivo,
    IBaseRepository<EventoLink> repEventoLink,
    IBaseRepository<EventoCandidatura> repEventoCandidatura,
    IBaseRepository<Membro> repMembro,
    IBaseRepository<Organizador> repOrganizador,
    IBaseRepository<TipoEvento> repTipoEvento,
    IBaseRepository<PendenciaModelo> repPendenciaModelo,
    IBaseRepository<Grupo> repGrupo,
    IBaseRepository<GrupoMembro> repGrupoMembro,
    EscalaFotografoConsultas escalaFotografoConsultas)
{
    /// <summary>Edição só conta quando o <c>UpdatedAt</c> passa do <c>CreatedAt</c> por mais que isto (C1).</summary>
    public const int ToleranciaEdicaoSegundos = 60;

    /// <summary>Selo Usando: última ação há até este número de dias.</summary>
    public const int DiasUsando = 7;

    /// <summary>Selo Esfriando: última ação de <c>DiasUsando + 1</c> até este número de dias; acima disso (ou sem ação) é Parado.</summary>
    public const int DiasEsfriando = 30;

    /// <summary>Semanas do gráfico (segunda a domingo, a atual incluída).</summary>
    public const int SemanasGrafico = 8;

    /// <summary>Itens da linha do tempo da ficha.</summary>
    public const int LimiteLinhaDoTempo = 50;

    /// <summary>Janela dos números "30 dias": hoje e os 29 dias anteriores (C7).</summary>
    private const int JanelaAcoesDias = 30;

    private const int LimitePageSize = 100;

    private readonly IBaseRepository<Assinante> _repAssinante = repAssinante;
    private readonly IBaseRepository<Evento> _repEvento = repEvento;
    private readonly IBaseRepository<EventoMembro> _repEventoMembro = repEventoMembro;
    private readonly IBaseRepository<EventoPendencia> _repEventoPendencia = repEventoPendencia;
    private readonly IBaseRepository<EventoArquivo> _repEventoArquivo = repEventoArquivo;
    private readonly IBaseRepository<EventoLink> _repEventoLink = repEventoLink;
    private readonly IBaseRepository<EventoCandidatura> _repEventoCandidatura = repEventoCandidatura;
    private readonly IBaseRepository<Membro> _repMembro = repMembro;
    private readonly IBaseRepository<Organizador> _repOrganizador = repOrganizador;
    private readonly IBaseRepository<TipoEvento> _repTipoEvento = repTipoEvento;
    private readonly IBaseRepository<PendenciaModelo> _repPendenciaModelo = repPendenciaModelo;
    private readonly IBaseRepository<Grupo> _repGrupo = repGrupo;
    private readonly IBaseRepository<GrupoMembro> _repGrupoMembro = repGrupoMembro;
    private readonly EscalaFotografoConsultas _escalaFotografoConsultas = escalaFotografoConsultas;

    // ---------------------------------------------------------------------------------------------------------------------------------
    // API pública
    // ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>Cartões por tipo e as 8 últimas semanas, só com contas ativas (C6).</summary>
    public async Task<AtividadeResumoResponse> ResumirAsync(DateOnly hoje, CancellationToken cancellationToken)
    {
        var inicioGrafico = SegundaDaSemana(hoje).AddDays(-7 * (SemanasGrafico - 1));
        var contas = (await CarregarContasAsync(null, true, cancellationToken)).ToList();
        var agregado = await AgregarAsync(null, contas, inicioGrafico, cancellationToken);

        var resposta = new AtividadeResumoResponse { Hoje = hoje };
        var semanas = Enumerable.Range(0, SemanasGrafico)
            .Select(i => new AtividadeSemana { Inicio = inicioGrafico.AddDays(7 * i) }).ToList();

        foreach (var conta in contas)
        {
            var tipo = TipoDaConta(conta);
            var item = Montar<AtividadeListItem>(conta, tipo, agregado, hoje);

            switch (tipo)
            {
                case TipoContaUso.Gratuito:
                    resposta.Gratuitos.Total++;
                    if (DiasDesdeUltimaAcao(item, hoje) is <= DiasEsfriando) resposta.Gratuitos.Com30Dias++;
                    break;
                default:
                    var cartao = tipo == TipoContaUso.Coordenador ? resposta.Coordenadores : resposta.FotografosPagos;
                    cartao.Total++;
                    if (item.Situacao == SituacaoUso.Usando) cartao.Com7Dias++;
                    if (item.Situacao is SituacaoUso.Usando or SituacaoUso.Esfriando) cartao.Com30Dias++;
                    if (item.Situacao == SituacaoUso.Parado) cartao.Paradas++;
                    break;
            }

            // Contas distintas com alguma ação em cada semana (uma conta conta uma vez por semana)
            if (!agregado.Dias.TryGetValue(conta.Id, out var dias)) continue;
            var indices = dias.Keys.Where(d => d >= inicioGrafico && d <= hoje)
                .Select(d => (d.DayNumber - inicioGrafico.DayNumber) / 7)
                .Where(i => i is >= 0 and < SemanasGrafico).Distinct();
            foreach (var i in indices)
            {
                if (tipo == TipoContaUso.Coordenador) semanas[i].Coordenadores++;
                else if (tipo == TipoContaUso.FotografoPago) semanas[i].FotografosPagos++;
                else semanas[i].Gratuitos++;
            }
        }

        resposta.Semanas = semanas;
        return resposta;
    }

    /// <summary>
    /// Lista paginada. <paramref name="ativo"/> nulo = todos. Busca só por nome e e-mail (nunca documento). Com <paramref name="situacao"/>
    /// preenchida o Gratuito não aparece (ele não tem selo). Ordem: última ação (sem ação por último), nome e Id.
    /// </summary>
    public async Task<PaginatedResponse<AtividadeListItem>> ListarAsync(
        DateOnly hoje, int page, int pageSize, string? busca, TipoContaUso? tipo, SituacaoUso? situacao, bool? ativo,
        CancellationToken cancellationToken)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, LimitePageSize);

        var contas = (await CarregarContasAsync(busca, ativo, cancellationToken))
            .Where(c => tipo is null || TipoDaConta(c) == tipo).ToList();
        var agregado = await AgregarAsync(null, contas, hoje.AddDays(-(JanelaAcoesDias - 1)), cancellationToken);

        var itens = contas.Select(c => Montar<AtividadeListItem>(c, TipoDaConta(c), agregado, hoje))
            .Where(i => situacao is null || i.Situacao == situacao)
            .OrderBy(i => i.UltimaAcaoEm is null)
            .ThenByDescending(i => i.UltimaAcaoEm)
            .ThenBy(i => i.ASS_NOME, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Id)
            .ToList();

        return new PaginatedResponse<AtividadeListItem>
        {
            TotalCount = itens.Count,
            Page = page,
            PageSize = pageSize,
            Data = itens.Skip((page - 1) * pageSize).Take(pageSize).ToList()
        };
    }

    /// <summary>Ficha da conta (cabeçalho + linha do tempo) ou nulo quando o assinante não existe (o Admin não está em <c>ASSINANTES</c>).</summary>
    public async Task<AtividadeContaModel?> ObterAsync(Guid id, DateOnly hoje, CancellationToken cancellationToken)
    {
        var conta = (await CarregarContasAsync(null, null, cancellationToken, id)).FirstOrDefault();
        if (conta is null) return null;

        var tipo = TipoDaConta(conta);
        var gratuito = tipo == TipoContaUso.Gratuito;
        var agregado = await AgregarAsync(id, [conta], hoje.AddDays(-(JanelaAcoesDias - 1)), cancellationToken);
        var model = Montar<AtividadeContaModel>(conta, tipo, agregado, hoje);

        // Linha do tempo: 1 consulta por fonte, com Take(50), dos registros tocados mais recentemente (pela última criação ou
        // edição válida de cada registro); cada registro vira até 2 pontos em memória (criação e edição). Os 50 mais recentes do registro
        // bastam para os 50 mais recentes da fonte (cada registro contribui com o seu maior ponto). Só ids, datas e o evento citado.
        var pontos = new List<Ponto>();
        foreach (var fonte in MontarFontes(id, gratuito))
        {
            var registros = await fonte.Registros
                .Where(r => (r.ContaCriacao && r.CreatedAt != null)
                            || (r.CreatedAt != null && r.UpdatedAt != null && r.UpdatedAt > r.CreatedAt.Value.AddSeconds(ToleranciaEdicaoSegundos)))
                .OrderByDescending(r => r.CreatedAt != null && r.UpdatedAt != null && r.UpdatedAt > r.CreatedAt.Value.AddSeconds(ToleranciaEdicaoSegundos)
                    ? r.UpdatedAt : r.CreatedAt)
                .Take(LimiteLinhaDoTempo)
                .ToListAsync(cancellationToken);

            foreach (var r in registros)
            {
                if (fonte.Criacao is { } criacao && r.ContaCriacao && r.CreatedAt is { } criadoEm)
                    pontos.Add(new Ponto { EventoId = r.EventoId, Quando = criadoEm, Tipo = criacao });
                if (fonte.Edicao is { } edicao && EhEdicao(r))
                    pontos.Add(new Ponto { EventoId = r.EventoId, Quando = r.UpdatedAt!.Value, Tipo = edicao });
            }
        }

        var recentes = pontos.OrderByDescending(p => p.Quando).ThenBy(p => (int)p.Tipo).Take(LimiteLinhaDoTempo).ToList();

        // Nome só dos eventos citados (uma consulta). Os ids vêm das próprias ações; na candidatura o evento é de outro coordenador
        var eventoIds = recentes.Where(p => p.EventoId != null).Select(p => p.EventoId!.Value).Distinct().ToList();
        var nomes = eventoIds.Count == 0
            ? []
            : await _repEvento.SelectContext().AsNoTracking()
                .Where(e => eventoIds.Contains(e.Id))
                .Select(e => new { e.Id, e.EVE_NOME })
                .ToDictionaryAsync(e => e.Id, e => e.EVE_NOME, cancellationToken);

        model.Linha = recentes.Select(p => new AtividadeLinhaItem
        {
            Tipo = p.Tipo,
            Quando = p.Quando,
            EventoNome = p.EventoId != null && nomes.TryGetValue(p.EventoId.Value, out var nome) ? nome : null
        }).ToList();
        return model;
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Contas
    // ---------------------------------------------------------------------------------------------------------------------------------

    private async Task<List<ContaLinha>> CarregarContasAsync(string? busca, bool? ativo, CancellationToken cancellationToken, Guid? id = null)
    {
        var query = _repAssinante.SelectContext().AsNoTracking();
        if (id is not null) query = query.Where(a => a.Id == id);
        if (ativo is not null) query = query.Where(a => a.ASS_ATIVO == ativo);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            query = query.Where(a => a.ASS_NOME.Contains(termo) || a.ASS_EMAIL.Contains(termo));
        }

        // Nunca projeta documento, telefone nem dados do Identity
        return await query
            .OrderBy(a => a.ASS_NOME).ThenBy(a => a.Id)
            .Select(a => new ContaLinha
            {
                Id = a.Id,
                Nome = a.ASS_NOME,
                Email = a.ASS_EMAIL,
                Ativo = a.ASS_ATIVO,
                Tipo = a.ASS_TIPO,
                PlanoTipo = a.Plano != null ? (TipoPlano?)a.Plano.PLA_TIPO : null,
                PlanoNome = a.Plano != null ? a.Plano.PLA_NOME : null,
                CadastradoEm = a.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>C4: Gratuito = ASS_TIPO 2; fotógrafo pago = ASS_TIPO 1 com plano Individual; coordenador = ASS_TIPO 1 com plano Organizador, nulo ou 0.</summary>
    private static TipoContaUso TipoDaConta(ContaLinha conta)
    {
        if (conta.Tipo == TipoAssinante.Fotografo) return TipoContaUso.Gratuito;
        return conta.PlanoTipo == TipoPlano.Individual ? TipoContaUso.FotografoPago : TipoContaUso.Coordenador;
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Fontes de ação (C3)
    // ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Fontes de ação. Cada uma vira um <see cref="Registro"/> (assinante, evento citado, datas e se a criação conta) por projeção simples
    /// no banco; o tipo de criação e de edição de cada fonte fica em <see cref="Fonte"/> (nulo = a fonte não conta aquele lado). <paramref name="contaId"/> filtra uma conta só (ficha); <paramref name="somenteCandidatura"/> deixa só a fonte do
    /// Gratuito.
    /// </summary>
    private List<Fonte> MontarFontes(Guid? contaId, bool somenteCandidatura = false)
    {
        // Candidato: a candidatura é gravada no assinante DONO da vaga; aqui ela é atribuída à conta candidata (Etapa 1, C5)
        var candidaturaFeita = _escalaFotografoConsultas.CandidaturasPorConta().Select(c => new Registro
        {
            AssinanteId = c.ContaId,
            EventoId = c.EventoId,
            CreatedAt = c.CreatedAt,
            UpdatedAt = null,
            ContaCriacao = true
        });
        var fontes = new List<Fonte> { new(candidaturaFeita, TipoAtividade.CandidaturaFeita, null) };
        if (somenteCandidatura) return Filtrar(fontes, contaId);

        // Os 7 tipos de evento padrão são gravações automáticas, não contam como criação; pendência do checklist (EVP_MODELO_ID) também não
        var nomesPadrao = TipoEventoPadrao.Nomes.ToArray();

        fontes.AddRange(
        [
            new(_repEvento.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.EVE_ASSINANTE_ID, EventoId = x.Id, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.EventoCriado, TipoAtividade.EventoEditado),

            new(_repEventoMembro.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.EVM_ASSINANTE_ID, EventoId = x.EVM_EVENTO_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.EscalaAdicionada, TipoAtividade.EscalaAlterada),

            new(_repEventoPendencia.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.EVP_ASSINANTE_ID, EventoId = x.EVP_EVENTO_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                ContaCriacao = x.EVP_MODELO_ID == null
            }), TipoAtividade.PendenciaCriada, TipoAtividade.PendenciaAtualizada),

            new(_repEventoArquivo.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.EVA_ASSINANTE_ID, EventoId = x.EVA_EVENTO_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.ArquivoEnviado, TipoAtividade.ArquivoSubstituido),

            new(_repEventoLink.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.EVL_ASSINANTE_ID, EventoId = x.EVL_EVENTO_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.LinkPublicoCriado, TipoAtividade.LinkPublicoAlterado),

            new(_repMembro.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.MEM_ASSINANTE_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.MembroCadastrado, TipoAtividade.MembroEditado),

            new(_repOrganizador.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.ORG_ASSINANTE_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.OrganizadorCadastrado, TipoAtividade.OrganizadorEditado),

            new(_repTipoEvento.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.TPE_ASSINANTE_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt,
                ContaCriacao = !nomesPadrao.Contains(x.TPE_NOME)
            }), TipoAtividade.TipoEventoCriado, TipoAtividade.TipoEventoEditado),

            new(_repPendenciaModelo.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.PEM_ASSINANTE_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.ChecklistCriado, TipoAtividade.ChecklistEditado),

            new(_repGrupo.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.GRU_ASSINANTE_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = true
            }), TipoAtividade.GrupoCriado, TipoAtividade.GrupoEditado),

            // Linha nova em GRUPOXMEMBRO feita mais de 60 s depois do grupo = o grupo foi editado (a criação do grupo grava as linhas juntas):
            // o "CreatedAt" do registro é o do grupo e o "UpdatedAt" é o da linha nova, então vale a mesma regra de edição
            new(_repGrupoMembro.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.GXM_ASSINANTE_ID, CreatedAt = x.Grupo!.CreatedAt, UpdatedAt = x.CreatedAt, ContaCriacao = false
            }), null, TipoAtividade.GrupoEditado),

            // Dono da vaga: a criação da candidatura é do candidato (fonte acima); aqui só a resposta (status alterado) conta
            new(_repEventoCandidatura.SelectContext().AsNoTracking().Select(x => new Registro
            {
                AssinanteId = x.ECA_ASSINANTE_ID, EventoId = x.ECA_EVENTO_ID, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt, ContaCriacao = false
            }), null, TipoAtividade.CandidaturaRespondida)
        ]);
        return Filtrar(fontes, contaId);
    }

    private static List<Fonte> Filtrar(List<Fonte> fontes, Guid? contaId) =>
        contaId is null
            ? fontes
            : [.. fontes.Select(f => f with { Registros = f.Registros.Where(r => r.AssinanteId == contaId) })];

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Agregação
    // ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Agrega no banco, por fonte (no máximo 3 consultas): (1) última criação e última edição por conta; (2) criações por conta e dia na
    /// janela; (3) edições por conta e dia na janela (só as que a fonte conta). A união entre fontes é em memória e só do agregado. Do
    /// Gratuito só vale a candidatura.
    /// </summary>
    private async Task<Agregado> AgregarAsync(Guid? contaId, List<ContaLinha> contas, DateOnly inicioJanela, CancellationToken cancellationToken)
    {
        var gratuitos = contas.Where(c => TipoDaConta(c) == TipoContaUso.Gratuito).Select(c => c.Id).ToHashSet();
        var somenteCandidatura = contaId is not null && contas.Count == 1 && gratuitos.Count == 1;
        var inicio = inicioJanela.ToDateTime(TimeOnly.MinValue);
        var agregado = new Agregado();

        foreach (var fonte in MontarFontes(contaId, somenteCandidatura))
        {
            // 1) Última criação e última edição válida (C1) de cada conta, em todo o histórico
            var ultimas = await fonte.Registros
                .GroupBy(r => r.AssinanteId)
                .Select(g => new
                {
                    AssinanteId = g.Key,
                    Criada = g.Max(r => r.ContaCriacao ? r.CreatedAt : null),
                    Editada = g.Max(r => r.CreatedAt != null && r.UpdatedAt != null
                                         && r.UpdatedAt > r.CreatedAt.Value.AddSeconds(ToleranciaEdicaoSegundos) ? r.UpdatedAt : null)
                })
                .ToListAsync(cancellationToken);

            foreach (var u in ultimas)
            {
                if (fonte.Criacao is { } tc && u.Criada is { } criada && !Ignorar(u.AssinanteId, tc, gratuitos))
                    RegistrarUltima(agregado, u.AssinanteId, criada, tc);
                if (fonte.Edicao is { } te && u.Editada is { } editada && !Ignorar(u.AssinanteId, te, gratuitos))
                    RegistrarUltima(agregado, u.AssinanteId, editada, te);
            }

            // 2) Criações por conta e dia na janela
            if (fonte.Criacao is { } criacao)
            {
                var porDia = await fonte.Registros
                    .Where(r => r.ContaCriacao && r.CreatedAt != null && r.CreatedAt >= inicio)
                    .GroupBy(r => new { r.AssinanteId, Dia = r.CreatedAt!.Value.Date })
                    .Select(g => new { g.Key.AssinanteId, g.Key.Dia, Quantidade = g.Count() })
                    .ToListAsync(cancellationToken);
                foreach (var d in porDia)
                    if (!Ignorar(d.AssinanteId, criacao, gratuitos)) RegistrarDia(agregado, d.AssinanteId, d.Dia, d.Quantidade);
            }

            // 3) Edições por conta e dia na janela
            if (fonte.Edicao is { } edicao)
            {
                var porDia = await fonte.Registros
                    .Where(r => r.CreatedAt != null && r.UpdatedAt != null && r.UpdatedAt >= inicio
                                && r.UpdatedAt > r.CreatedAt.Value.AddSeconds(ToleranciaEdicaoSegundos))
                    .GroupBy(r => new { r.AssinanteId, Dia = r.UpdatedAt!.Value.Date })
                    .Select(g => new { g.Key.AssinanteId, g.Key.Dia, Quantidade = g.Count() })
                    .ToListAsync(cancellationToken);
                foreach (var d in porDia)
                    if (!Ignorar(d.AssinanteId, edicao, gratuitos)) RegistrarDia(agregado, d.AssinanteId, d.Dia, d.Quantidade);
            }
        }

        return agregado;
    }

    private static void RegistrarUltima(Agregado agregado, Guid contaId, DateTime quando, TipoAtividade tipo)
    {
        if (!agregado.Ultima.TryGetValue(contaId, out var atual) || quando > atual.Quando)
            agregado.Ultima[contaId] = (quando, tipo);
    }

    private static void RegistrarDia(Agregado agregado, Guid contaId, DateTime dia, int quantidade)
    {
        if (!agregado.Dias.TryGetValue(contaId, out var dias)) agregado.Dias[contaId] = dias = [];
        var chave = DateOnly.FromDateTime(dia);
        dias[chave] = dias.GetValueOrDefault(chave) + quantidade;
    }

    /// <summary>C1: edição = UpdatedAt mais de <see cref="ToleranciaEdicaoSegundos"/> depois do CreatedAt (mesma regra das consultas, em memória).</summary>
    private static bool EhEdicao(Registro r) =>
        r.CreatedAt is { } criado && r.UpdatedAt is { } editado && editado > criado.AddSeconds(ToleranciaEdicaoSegundos);

    /// <summary>O Gratuito só tem como ação a candidatura (qualquer outra gravação antiga dele não conta).</summary>
    private static bool Ignorar(Guid contaId, TipoAtividade? tipo, HashSet<Guid> gratuitos) =>
        tipo != TipoAtividade.CandidaturaFeita && gratuitos.Contains(contaId);

    private static T Montar<T>(ContaLinha conta, TipoContaUso tipo, Agregado agregado, DateOnly hoje) where T : AtividadeListItem, new()
    {
        var item = new T
        {
            Id = conta.Id,
            ASS_NOME = conta.Nome,
            ASS_EMAIL = conta.Email,
            ASS_ATIVO = conta.Ativo,
            TipoConta = tipo,
            PlanoNome = conta.PlanoNome,
            CadastradoEm = conta.CadastradoEm
        };

        if (agregado.Ultima.TryGetValue(conta.Id, out var ultima))
        {
            item.UltimaAcaoEm = ultima.Quando;
            item.UltimaAcaoTipo = ultima.Tipo;
        }

        if (agregado.Dias.TryGetValue(conta.Id, out var dias))
        {
            var inicio30 = hoje.AddDays(-(JanelaAcoesDias - 1));
            var janela = dias.Where(d => d.Key >= inicio30 && d.Key <= hoje).ToList();
            item.Acoes30Dias = janela.Sum(d => d.Value);
            item.DiasComAcao30 = janela.Count;
        }

        // Gratuito nunca recebe selo (a tela mostra "Candidatou-se há N dias" ou "Sem candidaturas")
        if (tipo != TipoContaUso.Gratuito)
        {
            var dd = DiasDesdeUltimaAcao(item, hoje);
            item.Situacao = dd is null ? SituacaoUso.Parado
                : dd <= DiasUsando ? SituacaoUso.Usando
                : dd <= DiasEsfriando ? SituacaoUso.Esfriando
                : SituacaoUso.Parado;
        }

        return item;
    }

    /// <summary>Dias civis entre a última ação e hoje (0 = hoje); nulo sem ação.</summary>
    private static int? DiasDesdeUltimaAcao(AtividadeListItem item, DateOnly hoje) =>
        item.UltimaAcaoEm is null ? null : hoje.DayNumber - DateOnly.FromDateTime(item.UltimaAcaoEm.Value).DayNumber;

    private static DateOnly SegundaDaSemana(DateOnly dia) => dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7));

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Tipos internos (projeções; nunca saem na API)
    // ---------------------------------------------------------------------------------------------------------------------------------

    private sealed record Fonte(IQueryable<Registro> Registros, TipoAtividade? Criacao, TipoAtividade? Edicao);

    private sealed class Registro
    {
        public Guid AssinanteId { get; set; }
        public Guid? EventoId { get; set; }
        public DateTime? CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>Falso quando a criação não conta (gravação automática ou fonte só de edição).</summary>
        public bool ContaCriacao { get; set; }
    }

    /// <summary>Ponto da linha do tempo (em memória, só na ficha).</summary>
    private sealed class Ponto
    {
        public Guid? EventoId { get; set; }
        public DateTime Quando { get; set; }
        public TipoAtividade Tipo { get; set; }
    }

    private sealed class ContaLinha
    {
        public Guid Id { get; set; }
        public string Nome { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool Ativo { get; set; }
        public TipoAssinante Tipo { get; set; }
        public TipoPlano? PlanoTipo { get; set; }
        public string? PlanoNome { get; set; }
        public DateTime? CadastradoEm { get; set; }
    }

    private sealed class Agregado
    {
        public Dictionary<Guid, (DateTime Quando, TipoAtividade Tipo)> Ultima { get; } = [];
        public Dictionary<Guid, Dictionary<DateOnly, int>> Dias { get; } = [];
    }
}
