using AgendaFotografo.CrossCutting.Services.Arquivos;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models;
using AgendaFotografo.WebApi.Services.Candidaturas;
using AgendaFotografo.WebApi.Services.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Plano 25, lado do candidato: vagas abertas pelos coordenadores para a conta logada (Fotografo ou Assinante), pelo vínculo de documento.
/// A regra do vínculo mora só em <c>EscalaFotografoConsultas</c> e a da visibilidade só em <see cref="VagaConsultas"/>. Sem <c>[ModuloPlano]</c>:
/// o módulo é do DONO da vaga (conferido na consulta), não de quem se candidata. Vaga fora das condições = sempre o mesmo 404. Respostas
/// com <c>no-store</c>. Nunca loga documento, nome ou telefone.
/// </summary>
[Authorize(Roles = $"{RoleNames.Fotografo},{RoleNames.Assinante}")]
public class VagaController(
    VagaConsultas consultas,
    IBaseRepository<EventoCandidatura> repCandidatura,
    IBaseRepository<EventoArquivo> repEventoArquivo,
    IArquivoStorage arquivoStorage,
    ILogger<VagaController> logger) : AgendaFotografoController
{
    private readonly VagaConsultas _consultas = consultas;
    private readonly IBaseRepository<EventoCandidatura> _repCandidatura = repCandidatura;
    private readonly IBaseRepository<EventoArquivo> _repEventoArquivo = repEventoArquivo;
    private readonly IArquivoStorage _arquivoStorage = arquivoStorage;
    private readonly ILogger<VagaController> _logger = logger;

    private const string MsgNaoEncontrada = "Vaga não encontrada.";
    private const string MsgArquivoNaoEncontrado = "Arquivo não encontrado";
    private const string MsgJaCandidatou = "Você já se candidatou a esta vaga.";
    private const string MsgJaEscalado = "Você já está na escala deste evento.";

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
        base.OnActionExecuting(context);
    }

    private IActionResult SemVinculo() => StatusCode(StatusCodes.Status403Forbidden, AssinanteEscopo.MensagemSemVinculo);

    /// <summary>Vagas visíveis para a conta, por data, hora, nome e Id.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _consultas.ListarAsync(cancellationToken));
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Detalhe da vaga (lista branca). Sem vaga visível = 404.</summary>
    [HttpGet]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _consultas.ObterAsync(id, cancellationToken);
            if (model is null) return NotFound(MsgNaoEncontrada);
            return Ok(model);
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Só o flyer (tipo 1) de uma vaga visível. Outro tipo, sem vaga ou sem arquivo = 404.</summary>
    [HttpGet]
    public async Task<IActionResult> Arquivo(Guid id, int tipo, CancellationToken cancellationToken)
    {
        try
        {
            if (tipo != (int)TipoArquivoEvento.Flyer) return NotFound(MsgArquivoNaoEncontrado);

            var visivel = await _consultas.ObterVisivelAsync(id, cancellationToken);
            if (visivel is null) return NotFound(MsgArquivoNaoEncontrado);

            var registro = await _repEventoArquivo.SelectContext().AsNoTracking()
                .Where(x => x.EVA_EVENTO_ID == id && x.EVA_ASSINANTE_ID == visivel.AssinanteId && x.EVA_TIPO == TipoArquivoEvento.Flyer)
                .Select(x => new { x.EVA_CAMINHO, x.EVA_CONTENT_TYPE, x.EVA_NOME_ORIGINAL })
                .FirstOrDefaultAsync(cancellationToken);
            if (registro is null) return NotFound(MsgArquivoNaoEncontrado);

            var stream = await _arquivoStorage.AbrirAsync(registro.EVA_CAMINHO, cancellationToken);
            if (stream is null)
            {
                _logger.LogWarning("Flyer do evento {EventoId} existe no banco mas não foi encontrado no armazenamento.", id);
                return NotFound(MsgArquivoNaoEncontrado);
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, no-store";
            return File(stream, registro.EVA_CONTENT_TYPE, registro.EVA_NOME_ORIGINAL);
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Grava a candidatura (Aguardando). Já candidatado ou já escalado = 400; sem vaga visível = 404.</summary>
    [HttpPost]
    public async Task<IActionResult> Candidatar(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var visivel = await _consultas.ObterVisivelAsync(id, cancellationToken);
            if (visivel is null) return NotFound(MsgNaoEncontrada);

            var (candidaturas, escalados) = await _consultas.SituacaoAsync([id], cancellationToken);
            if (candidaturas.ContainsKey(id)) throw new Exception(MsgJaCandidatou);
            if (escalados.Contains(id)) throw new Exception(MsgJaEscalado);

            // O assinante e o membro vêm só do banco (consulta de visibilidade), nunca do body
            await _repCandidatura.InsertAsync(new EventoCandidatura
            {
                ECA_ASSINANTE_ID = visivel.AssinanteId,
                ECA_EVENTO_ID = id,
                ECA_MEMBRO_ID = visivel.MembroId,
                ECA_STATUS = StatusCandidatura.Aguardando
            }, cancellationToken);

            return Ok(new ApiResponse { Success = true, Message = "Candidatura enviada com sucesso" });
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (DbUpdateException ex)
        {
            // Corrida (clique duplo): o índice único (evento, membro) barrou a repetida
            var (candidaturas, _) = await _consultas.SituacaoAsync([id], cancellationToken);
            if (candidaturas.ContainsKey(id)) return BadRequest(MsgJaCandidatou);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Apaga a candidatura, só enquanto Aguardando (senão 400). Sem vaga visível ou sem candidatura = 404.</summary>
    [HttpDelete]
    public async Task<IActionResult> Desistir(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var visivel = await _consultas.ObterVisivelAsync(id, cancellationToken);
            if (visivel is null) return NotFound(MsgNaoEncontrada);

            // Candidaturas da conta neste evento (rastreadas); o vínculo vem do mesmo predicado
            var minhas = await _consultas.CandidaturasDaContaAsync(id, cancellationToken);
            if (minhas.Count == 0) return NotFound(MsgNaoEncontrada);
            var hoje = VagaConsultas.Hoje();
            // Regra 15: Aguardando a partir do dia do evento já vale como Recusada
            if (minhas.Any(c => CandidaturaRegras.Efetivo(c.ECA_STATUS, c.Evento!.EVE_DATA, hoje) != StatusCandidatura.Aguardando))
                throw new Exception("Só é possível desistir enquanto a candidatura aguarda resposta.");

            await _repCandidatura.DeleteRangeAsync(minhas.Select(c => c.Id), cancellationToken);
            return Ok(new ApiResponse { Success = true, Message = "Candidatura cancelada com sucesso" });
        }
        catch (AssinanteSemVinculoException) { return SemVinculo(); }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }
}
