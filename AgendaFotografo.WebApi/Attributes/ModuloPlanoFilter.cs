using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Planos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AgendaFotografo.WebApi.Attributes;

/// <summary>
/// Filtro global do plano (plano 24; ideia do <c>PermissaoFilter</c> do AgroGestor, só a parte do plano). Age só em endpoints com
/// <see cref="ModuloPlanoAttribute"/> (na classe ou na action) e só na role Assinante: as outras roles já foram barradas pelo
/// <c>[Authorize(Roles)]</c>, que roda antes, no middleware. Os módulos vêm do <see cref="ModulosAcesso"/> (banco, nunca claim).
/// Bloqueado = 403 em texto. O log traz só o AssinanteId e o módulo.
/// Plano 30: também trata o <see cref="SomenteOrganizadorAttribute"/> (recurso de equipe): plano Individual = 403 em texto com a mensagem
/// pronta do atributo. Essa checagem vem ANTES da de módulo, para o texto por recurso valer (ex.: "Grupos não estão disponíveis...").
/// </summary>
public class ModuloPlanoFilter(ICurrentUser currentUser, ModulosAcesso modulosAcesso, ILogger<ModuloPlanoFilter> logger)
    : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var exigidos = context.ActionDescriptor.EndpointMetadata.OfType<ModuloPlanoAttribute>()
            .Select(a => a.Modulo).Distinct().ToList();
        // Mais de um atributo (classe e action): vale o mais específico, que vem por último nos metadados do endpoint
        var somenteOrganizador = context.ActionDescriptor.EndpointMetadata.OfType<SomenteOrganizadorAttribute>().LastOrDefault();
        if ((exigidos.Count == 0 && somenteOrganizador is null) || !currentUser.IsAssinante) return;

        var acesso = await modulosAcesso.ObterAsync(context.HttpContext.RequestAborted);

        if (somenteOrganizador is not null && acesso.Tipo == TipoPlano.Individual)
        {
            logger.LogInformation("Recurso só do plano Organizador. AssinanteId={AssinanteId} Recurso={Recurso}", acesso.AssinanteId,
                context.ActionDescriptor.DisplayName);
            context.Result = new ObjectResult(somenteOrganizador.Mensagem) { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }

        foreach (var modulo in exigidos)
        {
            if (acesso.Modulos.Contains(modulo)) continue;

            logger.LogInformation("Módulo não liberado no plano. AssinanteId={AssinanteId} Modulo={Modulo}", acesso.AssinanteId, modulo);
            context.Result = new ObjectResult(ModulosCatalogo.MensagemBloqueio(modulo)) { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }
    }
}
