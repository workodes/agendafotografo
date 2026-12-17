using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Attributes;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models;
using AgendaFotografo.WebApi.Models.Cadastros;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Validators.Grupo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Grupos da equipe (plano 25), usados para liberar vagas de candidatura. Só Inativar/Ativar (sem Excluir). Todo dado é filtrado pelo
/// assinante do usuário logado (<see cref="AssinanteEscopo"/>); registro de outro assinante = 404. Módulo Candidaturas do plano.
/// </summary>
[Authorize(Roles = RoleNames.Assinante)]
[SomenteOrganizador("Grupos não estão disponíveis no seu plano.")]
[ModuloPlano(ModuloPlano.Candidaturas)]
public class GrupoController(
    IBaseRepository<Grupo> repGrupo,
    EfDbContext db,
    IUnitOfWork unitOfWork,
    AssinanteEscopo assinanteEscopo,
    ILogger<GrupoController> logger) : AgendaFotografoController
{
    private readonly IBaseRepository<Grupo> _repGrupo = repGrupo;
    private readonly EfDbContext _db = db;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly AssinanteEscopo _assinanteEscopo = assinanteEscopo;
    private readonly ILogger<GrupoController> _logger = logger;

    private const int PageSizeMaximo = 100;

    private const string MsgIdObrigatorio = "Id é obrigatório";
    private const string MsgNaoEncontrado = "Grupo não encontrado";
    private const string MsgNomeDuplicado = "Já existe um grupo com este nome.";
    private const string MsgMembroNaoEncontrado = "Membro não encontrado.";
    private const string MsgMembroInativo = "Membro inativo.";

    private IActionResult SemVinculo() => StatusCode(StatusCodes.Status403Forbidden, AssinanteEscopo.MensagemSemVinculo);

    /// <summary>Lista paginada. Ativo: "true" (padrão), "false" ou "todos"; outro valor = 400.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken, int page = 1, int pageSize = 25,
        string? busca = null, string? ativo = "true")
    {
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            page = Math.Max(page, 1);
            pageSize = pageSize < 1 ? 25 : Math.Min(pageSize, PageSizeMaximo);

            var query = _repGrupo.SelectContext().AsNoTracking().Where(x => x.GRU_ASSINANTE_ID == assinanteId);

            if (string.IsNullOrWhiteSpace(ativo))
                query = query.Where(x => x.GRU_ATIVO);
            else if (ativo.Trim().Equals("todos", StringComparison.OrdinalIgnoreCase))
            {
                // Todos: sem filtro de status
            }
            else if (bool.TryParse(ativo.Trim(), out var somenteAtivo))
                query = query.Where(x => x.GRU_ATIVO == somenteAtivo);
            else
                throw new Exception("Filtro de status inválido");

            if (!string.IsNullOrWhiteSpace(busca))
            {
                var termo = busca.Trim();
                query = query.Where(x => x.GRU_NOME.Contains(termo));
            }

            var total = await query.CountAsync(cancellationToken);
            var dados = await query
                .OrderBy(x => x.GRU_NOME).ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new GrupoListItem
                {
                    Id = x.Id,
                    GRU_NOME = x.GRU_NOME,
                    GRU_ATIVO = x.GRU_ATIVO,
                    QtdMembros = _db.GrupoMembros.Count(m => m.GXM_GRUPO_ID == x.Id && m.GXM_ASSINANTE_ID == assinanteId)
                })
                .ToListAsync(cancellationToken);

            return Ok(new PaginatedResponse<GrupoListItem>
            {
                TotalCount = total,
                Page = page,
                PageSize = pageSize,
                Data = dados
            });
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            var grupo = await _repGrupo.SelectContext().AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id && x.GRU_ASSINANTE_ID == assinanteId, cancellationToken);
            if (grupo is null) return NotFound(MsgNaoEncontrado);

            return Ok(await ParaModelAsync(grupo, assinanteId, cancellationToken));
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] GrupoModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            Normalizar(model);
            var error = ValidationHelper.ValidateModel(model, new GrupoValidator());
            if (error is not null) { await _unitOfWork.RollbackAsync(cancellationToken); return BadRequest(error); }

            await GarantirNomeUnicoAsync(assinanteId, model.GRU_NOME, null, cancellationToken);
            await ValidarMembrosAsync(assinanteId, model.MembroIds, [], cancellationToken);

            // O assinante vem só do escopo; o GRU_ATIVO do body é ignorado (nasce ativo)
            var grupo = new Grupo { GRU_ASSINANTE_ID = assinanteId, GRU_NOME = model.GRU_NOME, GRU_ATIVO = true };
            await _repGrupo.InsertTransactionAsync(grupo, cancellationToken);

            foreach (var membroId in model.MembroIds)
                _db.GrupoMembros.Add(new GrupoMembro { GXM_ASSINANTE_ID = assinanteId, GXM_GRUPO_ID = grupo.Id, GXM_MEMBRO_ID = membroId });

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return Ok(await ParaModelAsync(grupo, assinanteId, cancellationToken));
        }
        catch (AssinanteSemVinculoException)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return SemVinculo();
        }
        catch (DbUpdateException ex) when (EhDuplicidade(ex))
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(MsgNomeDuplicado);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    [HttpPut]
    public async Task<IActionResult> Atualizar([FromBody] GrupoModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            Normalizar(model);
            var error = ValidationHelper.ValidateModel(model, new GrupoValidator());
            if (error is not null) { await _unitOfWork.RollbackAsync(cancellationToken); return BadRequest(error); }

            if (model.Id is null || model.Id == Guid.Empty)
                throw new Exception(MsgIdObrigatorio);

            // Entidade rastreada, carregada por Id E assinante (de outro assinante = 404)
            var grupo = await _repGrupo.SelectContext()
                .FirstOrDefaultAsync(x => x.Id == model.Id && x.GRU_ASSINANTE_ID == assinanteId, cancellationToken);
            if (grupo is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            await GarantirNomeUnicoAsync(assinanteId, model.GRU_NOME, grupo.Id, cancellationToken);

            // Sincroniza os membros (como no PlanoController): remove os que saíram e insere os novos
            var atuais = await _db.GrupoMembros
                .Where(x => x.GXM_GRUPO_ID == grupo.Id && x.GXM_ASSINANTE_ID == assinanteId)
                .ToListAsync(cancellationToken);
            var idsAtuais = atuais.Select(x => x.GXM_MEMBRO_ID).ToHashSet();
            await ValidarMembrosAsync(assinanteId, model.MembroIds, idsAtuais, cancellationToken);

            var pedidos = model.MembroIds.ToHashSet();
            foreach (var atual in atuais.Where(a => !pedidos.Contains(a.GXM_MEMBRO_ID)))
                _db.GrupoMembros.Remove(atual);
            foreach (var membroId in pedidos.Where(m => !idsAtuais.Contains(m)))
                _db.GrupoMembros.Add(new GrupoMembro { GXM_ASSINANTE_ID = assinanteId, GXM_GRUPO_ID = grupo.Id, GXM_MEMBRO_ID = membroId });

            grupo.GRU_NOME = model.GRU_NOME;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return Ok(await ParaModelAsync(grupo, assinanteId, cancellationToken));
        }
        catch (AssinanteSemVinculoException)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return SemVinculo();
        }
        catch (DbUpdateException ex) when (EhDuplicidade(ex))
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(MsgNomeDuplicado);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Inativa o grupo (GRU_ATIVO = false): deixa de liberar vagas. Idempotente.</summary>
    [HttpPost]
    public Task<IActionResult> Inativar(Guid id, CancellationToken cancellationToken)
        => AlterarSituacaoAsync(id, false, cancellationToken);

    /// <summary>Reativa o grupo (GRU_ATIVO = true). Idempotente.</summary>
    [HttpPost]
    public Task<IActionResult> Ativar(Guid id, CancellationToken cancellationToken)
        => AlterarSituacaoAsync(id, true, cancellationToken);

    /// <summary>Combo ordenado por nome. Inativos só aparecem com SomenteAtivos=false; IncluirId traz o grupo informado mesmo inativo.</summary>
    [HttpGet]
    public async Task<IActionResult> Opcoes(CancellationToken cancellationToken, bool somenteAtivos = true, Guid? incluirId = null)
    {
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            var query = _repGrupo.SelectContext().AsNoTracking().Where(x => x.GRU_ASSINANTE_ID == assinanteId);
            if (somenteAtivos)
                query = incluirId is not null && incluirId != Guid.Empty
                    ? query.Where(x => x.GRU_ATIVO || x.Id == incluirId)
                    : query.Where(x => x.GRU_ATIVO);

            var opcoes = await query.OrderBy(x => x.GRU_NOME).ThenBy(x => x.Id)
                .Select(x => new OpcaoModel { Id = x.Id, Nome = x.GRU_NOME })
                .ToListAsync(cancellationToken);

            return Ok(opcoes);
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    private async Task<IActionResult> AlterarSituacaoAsync(Guid id, bool ativo, CancellationToken cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);

            var grupo = await _repGrupo.SelectContext()
                .FirstOrDefaultAsync(x => x.Id == id && x.GRU_ASSINANTE_ID == assinanteId, cancellationToken);
            if (grupo is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            grupo.GRU_ATIVO = ativo;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            return Ok(await ParaModelAsync(grupo, assinanteId, cancellationToken));
        }
        catch (AssinanteSemVinculoException)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return SemVinculo();
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Nome único por assinante, sem diferenciar maiúsculas e contando os inativos.</summary>
    private async Task GarantirNomeUnicoAsync(Guid assinanteId, string nome, Guid? idAtual, CancellationToken cancellationToken)
    {
        var minusculo = nome.ToLower();
        var existe = await _repGrupo.AnyAsync(x =>
            x.GRU_ASSINANTE_ID == assinanteId &&
            (idAtual == null || x.Id != idAtual) &&
            (x.GRU_NOME == nome || x.GRU_NOME.ToLower() == minusculo), cancellationToken);
        if (existe) throw new Exception(MsgNomeDuplicado);
    }

    /// <summary>Membro de outro assinante (ou inexistente) = "Membro não encontrado."; inativo só fica se já estava no grupo.</summary>
    private async Task ValidarMembrosAsync(Guid assinanteId, List<Guid> pedidos, HashSet<Guid> jaNoGrupo, CancellationToken cancellationToken)
    {
        if (pedidos.Count == 0) return;

        var membros = await _db.Membros.AsNoTracking()
            .Where(x => x.MEM_ASSINANTE_ID == assinanteId && pedidos.Contains(x.Id))
            .Select(x => new { x.Id, x.MEM_ATIVO })
            .ToListAsync(cancellationToken);

        if (membros.Count != pedidos.Count) throw new Exception(MsgMembroNaoEncontrado);
        if (membros.Any(m => !m.MEM_ATIVO && !jaNoGrupo.Contains(m.Id))) throw new Exception(MsgMembroInativo);
    }

    /// <summary>Violação do índice único (chave duplicada) do MySQL.</summary>
    private static bool EhDuplicidade(DbUpdateException ex)
        => ex.InnerException is MySqlConnector.MySqlException { ErrorCode: MySqlConnector.MySqlErrorCode.DuplicateKeyEntry }
           || (ex.InnerException?.Message ?? string.Empty).Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase);

    private static void Normalizar(GrupoModel m)
    {
        m.GRU_NOME = (m.GRU_NOME ?? string.Empty).Trim();
        m.MembroIds = [.. (m.MembroIds ?? []).Where(i => i != Guid.Empty).Distinct()];
    }

    private async Task<GrupoModel> ParaModelAsync(Grupo g, Guid assinanteId, CancellationToken cancellationToken)
    {
        var membros = await _db.GrupoMembros.AsNoTracking()
            .Where(x => x.GXM_GRUPO_ID == g.Id && x.GXM_ASSINANTE_ID == assinanteId)
            .Join(_db.Membros.AsNoTracking(), x => x.GXM_MEMBRO_ID, m => m.Id, (x, m) => m)
            .OrderBy(m => m.MEM_NOME).ThenBy(m => m.Id)
            .Select(m => new GrupoMembroItem
            {
                Id = m.Id,
                MEM_NOME = m.MEM_NOME,
                MEM_INSTAGRAM = m.MEM_INSTAGRAM,
                MEM_FUNCAO = m.MEM_FUNCAO,
                MEM_ATIVO = m.MEM_ATIVO
            })
            .ToListAsync(cancellationToken);

        return new GrupoModel
        {
            Id = g.Id,
            GRU_NOME = g.GRU_NOME,
            GRU_ATIVO = g.GRU_ATIVO,
            MembroIds = [.. membros.Select(m => m.Id)],
            Membros = membros
        };
    }
}
