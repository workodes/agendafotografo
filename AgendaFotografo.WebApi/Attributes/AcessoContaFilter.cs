using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Planos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AgendaFotografo.WebApi.Attributes;

/// <summary>
/// Filtro global do bloqueio por falta de pagamento (plano 35), registrado antes do <see cref="ModuloPlanoFilter"/> e depois da autenticação
/// e do <c>[Authorize(Roles)]</c> (middleware). Só age na role Assinante; endpoint anônimo é ignorado mesmo com token. Nega por padrão: passa
/// só o que tem <see cref="LiberadoSemPagamentoAttribute"/>. Quem decide o bloqueio é o <see cref="AcessoConta"/> (banco, nunca claim).
/// Bloqueado = 402 em texto, <c>no-store</c>. Falha ao ler a situação libera. O log traz só o AssinanteId.
/// </summary>
public class AcessoContaFilter(ICurrentUser currentUser, ModulosAcesso modulosAcesso, AcessoConta acessoConta, ILogger<AcessoContaFilter> logger)
    : IAsyncAuthorizationFilter
{
    public const string Mensagem = "Seu acesso está bloqueado. Veja Minha assinatura para continuar.";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metadados = context.ActionDescriptor.EndpointMetadata;
        if (metadados.OfType<IAllowAnonymous>().Any() || !currentUser.IsAssinante || !acessoConta.RegraAtiva) return;

        var liberado = metadados.OfType<LiberadoSemPagamentoAttribute>().LastOrDefault();
        if (liberado is { SomenteIndividual: false }) return;

        var cancellationToken = context.HttpContext.RequestAborted;
        ModulosUsuario conta;
        try
        {
            conta = await modulosAcesso.ObterAsync(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("Falha ao ler o acesso da conta. Erro={Erro}", ex.GetType().Name);
            return;
        }

        if (conta.AssinanteId is not { } assinanteId) return; // sem vínculo: o controller responde 403
        if (liberado is not null && conta.Tipo == TipoPlano.Individual) return;
        if (!(await acessoConta.ObterAsync(assinanteId, cancellationToken)).Bloqueado) return;

        logger.LogInformation("Acesso bloqueado por falta de pagamento. AssinanteId={AssinanteId}", assinanteId);
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.Result = new ObjectResult(Mensagem) { StatusCode = StatusCodes.Status402PaymentRequired };
    }
}
