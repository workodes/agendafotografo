using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Assinatura;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Assinatura da própria conta (plano 32; só a role Assinante, Admin e Fotografo = 403). Sem <c>[ModuloPlano]</c>. Tenant sempre pelo
/// <see cref="AssinanteEscopo"/>. Toda resposta é <c>no-store</c>. Falha do Asaas é sempre 400 em texto, <b>nunca 401 ou 403</b> (o SPA
/// derrubaria a sessão ou recarregaria os módulos). Nada é cobrado nesta etapa.
/// </summary>
[Authorize(Roles = RoleNames.Assinante)]
public class AssinaturaController(
    EfDbContext db,
    AssinanteEscopo assinanteEscopo,
    AsaasSettings settings,
    AsaasClientes asaasClientes,
    ILogger<AssinaturaController> logger) : AgendaFotografoController
{
    private readonly EfDbContext _db = db;
    private readonly AssinanteEscopo _assinanteEscopo = assinanteEscopo;
    private readonly AsaasSettings _settings = settings;
    private readonly AsaasClientes _asaasClientes = asaasClientes;
    private readonly ILogger<AssinaturaController> _logger = logger;

    private const string MsgPronto = "Cadastro de pagamento pronto. A assinatura ainda não está disponível.";

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        base.OnActionExecuting(context);
    }

    private IActionResult SemVinculo() => StatusCode(StatusCodes.Status403Forbidden, AssinanteEscopo.MensagemSemVinculo);

    /// <summary>Plano da conta e o que falta para continuar. Só lê o banco; não chama o Asaas.</summary>
    [HttpGet]
    public async Task<IActionResult> Situacao(CancellationToken cancellationToken)
    {
        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);
            var conta = await _db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
                .Select(a => new
                {
                    a.ASS_CPF_CNPJ,
                    PlanoNome = a.Plano != null ? a.Plano.PLA_NOME : null,
                    PlanoValor = a.Plano != null ? a.Plano.PLA_VALOR : 0m
                })
                .FirstAsync(cancellationToken);

            var mensagem = _settings.Ambiente is null ? AsaasClientes.MsgIndisponivel
                : conta.PlanoValor <= 0 ? AsaasClientes.MsgSemCobranca
                : null;

            return Ok(new SituacaoAssinaturaResponse
            {
                Disponivel = mensagem is null,
                Mensagem = mensagem,
                PlanoNome = conta.PlanoNome,
                PlanoValor = conta.PlanoValor,
                PrecisaDocumento = string.IsNullOrWhiteSpace(conta.ASS_CPF_CNPJ)
            });
        }
        catch (AssinanteSemVinculoException)
        {
            return SemVinculo();
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Cria (ou atualiza) o cadastro da conta como cliente no Asaas. Limite de 10 por minuto por conta (429 em texto).</summary>
    [HttpPost]
    [EnableRateLimiting(Setup.PoliticaPrepararCliente)]
    public async Task<IActionResult> PrepararCliente([FromBody] PrepararClienteModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        try
        {
            var assinanteId = await _assinanteEscopo.ObterAssinanteIdAsync(cancellationToken);
            await _asaasClientes.GarantirAsync(assinanteId, model.ASS_CPF_CNPJ, cancellationToken);
            return Ok(new PrepararClienteResponse { Mensagem = MsgPronto });
        }
        catch (AssinanteSemVinculoException)
        {
            return SemVinculo();
        }
        // Antes do ErrorHelper: ele gravaria a exceção no log, com a description do Asaas junto
        catch (AsaasException ex)
        {
            _logger.LogWarning("Preparo do cliente no Asaas falhou. Tipo={Tipo} Codigo={Codigo}", ex.Tipo, ex.CodigoHttp);
            return BadRequest(ex.Tipo == AsaasTipoErro.RequisicaoInvalida ? ex.Message : AsaasClientes.MsgFalha);
        }
        catch (Exception ex)
        {
            var texto = ErrorHelper.Seguro(ex, _logger);
            return BadRequest(texto == ErrorHelper.MensagemErroInterno ? AsaasClientes.MsgFalha : texto);
        }
    }
}
