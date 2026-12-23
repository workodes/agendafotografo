using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Asaas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Conexão com o Asaas (plano 31). Só Admin (anônimo = 401; Assinante e Fotografo = 403). Sem tabela e sem cache; resposta <c>no-store</c>.
/// Responde 200 mesmo quando o Asaas recusa a chave: repassar o 401 derrubaria a sessão do Admin no SPA. A chave nunca sai na resposta.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class AsaasController(AsaasSettings settings, AsaasClient asaasClient, ILogger<AsaasController> logger) : AgendaFotografoController
{
    private readonly AsaasSettings _settings = settings;
    private readonly AsaasClient _asaasClient = asaasClient;
    private readonly ILogger<AsaasController> _logger = logger;

    /// <summary><c>{ Situacao, Ambiente, Mensagem }</c>. Só chama o Asaas quando há chave e a configuração passa na conferência.</summary>
    [HttpGet]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            if (!_settings.Ligado)
                return Resposta(SituacaoAsaas.Desligado, "Pagamento desligado: a chave do Asaas não foi configurada.");

            if (_settings.ProblemaConfiguracao is { } problema)
                return Resposta(SituacaoAsaas.ConfiguracaoInvalida, problema);

            var ambiente = _settings.Ambiente!.Value;
            try
            {
                await _asaasClient.VerificarConexaoAsync(cancellationToken);
            }
            catch (AsaasException ex)
            {
                var (situacao, mensagem) = ex.Tipo switch
                {
                    AsaasTipoErro.ChaveRecusada => (SituacaoAsaas.ChaveRecusada, "O Asaas recusou a chave. Confira se ela está ativa ou gere outra."),
                    AsaasTipoErro.AcessoNegado => (SituacaoAsaas.AcessoNegado, "O Asaas negou o acesso. Confira as permissões da chave."),
                    AsaasTipoErro.LimiteAtingido => (SituacaoAsaas.LimiteAtingido, "Limite de consultas do Asaas atingido. Tente mais tarde."),
                    _ => (SituacaoAsaas.SemResposta, "O Asaas não respondeu como esperado. Tente de novo em alguns minutos.")
                };
                return Resposta(situacao, mensagem, ambiente);
            }

            return Resposta(SituacaoAsaas.Conectado, $"Asaas conectado ({AsaasSettings.Nome(ambiente)})", ambiente);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    private OkObjectResult Resposta(SituacaoAsaas situacao, string mensagem, AmbienteAsaas? ambiente = null) =>
        Ok(new AsaasStatusResponse { Situacao = situacao, Ambiente = ambiente, Mensagem = mensagem });
}
