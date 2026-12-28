using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Attributes;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Assinatura;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Assinatura da própria conta (planos 32 e 33; só a role Assinante, Admin e Fotografo = 403). Sem <c>[ModuloPlano]</c>. Tenant sempre pelo
/// <see cref="AssinanteEscopo"/>. Toda resposta é <c>no-store</c>. Falha é sempre 400 em texto, <b>nunca 401 ou 403</b> por causa do Asaas
/// (o SPA derrubaria a sessão ou recarregaria os módulos). As regras ficam no serviço <see cref="Assinaturas"/>.
/// </summary>
[Authorize(Roles = RoleNames.Assinante)]
[LiberadoSemPagamento]
public class AssinaturaController(
    Assinaturas assinaturas,
    AssinanteEscopo assinanteEscopo,
    AcessoConta acessoConta,
    ILogger<AssinaturaController> logger) : AgendaFotografoController
{
    private readonly Assinaturas _assinaturas = assinaturas;
    private readonly AssinanteEscopo _assinanteEscopo = assinanteEscopo;
    private readonly AcessoConta _acessoConta = acessoConta;
    private readonly ILogger<AssinaturaController> _logger = logger;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        base.OnActionExecuting(context);
    }

    /// <summary>Plano, assinatura e o que falta para continuar. Só lê o banco; não chama o Asaas.</summary>
    [HttpGet]
    public Task<IActionResult> Situacao(CancellationToken cancellationToken) =>
        ExecutarAsync(assinanteId => ResponderSituacaoAsync(assinanteId, cancellationToken), cancellationToken);

    /// <summary>Devolve o link de pagamento. Divide com o <c>Conferir</c> o limite de 10 por minuto por conta (429 em texto).</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public async Task<IActionResult> Assinar([FromBody] AssinarModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        return await ExecutarAsync(async assinanteId =>
            Ok(new AssinarResponse { Link = await _assinaturas.AssinarAsync(assinanteId, model, cancellationToken) }), cancellationToken);
    }

    /// <summary>Confere no Asaas (volta do pagamento ou botão) e devolve a situação atualizada.</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public Task<IActionResult> Conferir(CancellationToken cancellationToken) =>
        ExecutarAsync(async assinanteId =>
        {
            await _assinaturas.ConferirAsync(assinanteId, cancellationToken);
            return await ResponderSituacaoAsync(assinanteId, cancellationToken);
        }, cancellationToken);

    /// <summary>Cancela a assinatura e devolve a situação (plano 36). Repetir não dá erro.</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public Task<IActionResult> Cancelar(CancellationToken cancellationToken) =>
        ExecutarAsync(async assinanteId =>
        {
            await _assinaturas.CancelarAsync(assinanteId, cancellationToken);
            return await ResponderSituacaoAsync(assinanteId, cancellationToken);
        }, cancellationToken);

    /// <summary>Encerra a assinatura em atraso sem fatura pagável e devolve o link do pagamento novo (plano 36, Ajuste 1).</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public async Task<IActionResult> VoltarAAssinar([FromBody] AssinarModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        return await ExecutarAsync(async assinanteId =>
            Ok(new AssinarResponse { Link = await _assinaturas.VoltarAAssinarAsync(assinanteId, model, cancellationToken) }),
            cancellationToken);
    }

    /// <summary>Devolve o link do Checkout que troca o cartão (plano 36).</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public Task<IActionResult> TrocarCartao(CancellationToken cancellationToken) =>
        ExecutarAsync(async assinanteId =>
            Ok(new AssinarResponse { Link = await _assinaturas.TrocarCartaoAsync(assinanteId, cancellationToken) }), cancellationToken);

    /// <summary>Devolve o link da fatura vencida (plano 36).</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public Task<IActionResult> Fatura(CancellationToken cancellationToken) =>
        ExecutarAsync(async assinanteId =>
            Ok(new AssinarResponse { Link = await _assinaturas.ObterFaturaAsync(assinanteId, cancellationToken) }), cancellationToken);

    /// <summary>Cobranças da conta, lidas do Asaas na hora (plano 36).</summary>
    [HttpGet]
    [EnableRateLimiting(Setup.PoliticaAssinatura)]
    public Task<IActionResult> Historico(CancellationToken cancellationToken) =>
        ExecutarAsync(async assinanteId => Ok(await _assinaturas.ObterHistoricoAsync(assinanteId, cancellationToken)), cancellationToken);

    private async Task<IActionResult> ResponderSituacaoAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        var situacao = await _assinaturas.ObterSituacaoAsync(assinanteId, cancellationToken);
        situacao.AcessoBloqueado = (await _acessoConta.ObterParaTelaAsync(assinanteId, cancellationToken)).Bloqueado;
        return Ok(situacao);
    }

    private async Task<IActionResult> ExecutarAsync(Func<Guid, Task<IActionResult>> acao, CancellationToken cancellationToken)
    {
        try
        {
            return await acao(await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken));
        }
        catch (AssinanteSemVinculoException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, AssinanteEscopo.MensagemSemVinculo);
        }
        catch (Exception ex)
        {
            var texto = ErrorHelper.Seguro(ex, _logger);
            return BadRequest(texto == ErrorHelper.MensagemErroInterno ? Assinaturas.MsgFalha : texto);
        }
    }
}
