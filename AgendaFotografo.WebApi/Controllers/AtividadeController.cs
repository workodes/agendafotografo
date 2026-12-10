using AgendaFotografo.Domain.Constants;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Atividade;
using AgendaFotografo.WebApi.Services.Atividade;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// "Uso das contas" do Admin (plano 29): mede se cada conta usa a plataforma só pelo que ela criou ou editou (ver
/// <see cref="AtividadeConsultas"/>). Só Admin (anônimo = 401; Assinante e Fotografo = 403); só leitura; toda resposta é <c>no-store</c>.
/// Não lê financeiro, agenda pessoal, <c>LastLogin</c> nem Identity, não devolve documento e não registra log por chamada
/// (nunca logar documento, e-mail ou nome).
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class AtividadeController(AtividadeConsultas atividadeConsultas, ILogger<AtividadeController> logger) : AgendaFotografoController
{
    private const int PageSizeMaximo = 100;
    private const int PageSizePadrao = 25;
    private const string MsgFiltroInvalido = "Filtro inválido";

    private readonly AtividadeConsultas _atividadeConsultas = atividadeConsultas;
    private readonly ILogger<AtividadeController> _logger = logger;

    /// <summary>Cartões por tipo de conta (só contas ativas) e as 8 últimas semanas (segunda a domingo) com contas distintas com ação.</summary>
    [HttpGet]
    public async Task<IActionResult> Resumo(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var hoje = DateOnly.FromDateTime(DateTime.Now);
            return Ok(await _atividadeConsultas.ResumirAsync(hoje, cancellationToken));
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Lista paginada. <c>tipo</c> 1 a 3 (<see cref="TipoContaUso"/>), <c>situacao</c> 1 a 3 (<see cref="SituacaoUso"/>; com ela o Gratuito não
    /// aparece), <c>ativo</c> "true" (padrão) | "false" | "todos"; valor inválido = 400 "Filtro inválido". Busca só por nome e e-mail.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken, int page = 1, int pageSize = PageSizePadrao,
        string? busca = null, int? tipo = null, int? situacao = null, string? ativo = "true")
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            page = Math.Max(page, 1);
            pageSize = pageSize < 1 ? PageSizePadrao : Math.Min(pageSize, PageSizeMaximo);

            if (tipo is not null && !Enum.IsDefined(typeof(TipoContaUso), tipo.Value)) throw new Exception(MsgFiltroInvalido);
            if (situacao is not null && !Enum.IsDefined(typeof(SituacaoUso), situacao.Value)) throw new Exception(MsgFiltroInvalido);

            bool? filtroAtivo;
            if (string.IsNullOrWhiteSpace(ativo))
                filtroAtivo = true;
            else if (ativo.Trim().Equals("todos", StringComparison.OrdinalIgnoreCase))
                filtroAtivo = null;
            else if (bool.TryParse(ativo.Trim(), out var valorAtivo))
                filtroAtivo = valorAtivo;
            else
                throw new Exception(MsgFiltroInvalido);

            var hoje = DateOnly.FromDateTime(DateTime.Now);
            return Ok(await _atividadeConsultas.ListarAsync(
                hoje, page, pageSize, busca,
                tipo is null ? null : (TipoContaUso)tipo.Value,
                situacao is null ? null : (SituacaoUso)situacao.Value,
                filtroAtivo, cancellationToken));
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Ficha da conta: cabeçalho e linha do tempo (até 50 ações, da mais recente). 404 texto "Conta não encontrada".</summary>
    [HttpGet]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var hoje = DateOnly.FromDateTime(DateTime.Now);
            var conta = await _atividadeConsultas.ObterAsync(id, hoje, cancellationToken);
            return conta is null ? NotFound("Conta não encontrada") : Ok(conta);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }
}
