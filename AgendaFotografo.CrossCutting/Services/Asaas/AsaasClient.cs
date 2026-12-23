using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace AgendaFotografo.CrossCutting.Services.Asaas;

/// <summary>
/// Chamadas à API do Asaas (plano 31). Registrado com <c>AddHttpClient</c> no <c>Setup.cs</c>: tempo limite de 60 s, sem redirecionamento
/// automático e com <see cref="CabecalhoChave"/> oculto nos logs. Nenhuma repetição automática. Todo erro vira <see cref="AsaasException"/>
/// num ponto único. Log só com o código HTTP e o tipo do erro: nunca a chave, os cabeçalhos ou o corpo da resposta.
/// </summary>
public class AsaasClient(HttpClient http, AsaasSettings settings, ILogger<AsaasClient> logger)
{
    public const string CabecalhoChave = "access_token";
    public const string AgenteUsuario = "quemclica";
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan TempoLimiteVerificacao = TimeSpan.FromSeconds(10);

    private readonly HttpClient _http = http;
    private readonly AsaasSettings _settings = settings;
    private readonly ILogger<AsaasClient> _logger = logger;

    /// <summary>
    /// Confere chave e acesso listando um cliente (só leitura, permissão <c>CUSTOMER:READ</c>). A resposta pode ter dados de cliente:
    /// só o código HTTP é usado e o corpo não é lido. Sem exceção = conectado.
    /// </summary>
    public async Task VerificarConexaoAsync(CancellationToken cancellationToken)
    {
        using var resposta = await EnviarAsync(HttpMethod.Get, "customers?limit=1", null, TempoLimiteVerificacao,
            HttpCompletionOption.ResponseHeadersRead, lerDescricaoDoErro: false, cancellationToken);
    }

    /// <summary>
    /// Ponto único de envio. <paramref name="caminho"/> é relativo ao endereço oficial (ex.: <c>customers</c>). Só devolve respostas 2xx.
    /// </summary>
    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, HttpContent? conteudo, TimeSpan tempoLimite,
        HttpCompletionOption leitura, bool lerDescricaoDoErro, CancellationToken cancellationToken)
    {
        if (!_settings.Ligado)
            throw new AsaasException(AsaasTipoErro.Configuracao, "A chave do Asaas não foi configurada.");
        if (_settings.ProblemaConfiguracao is { } problema)
            throw new AsaasException(AsaasTipoErro.Configuracao, problema);

        using var requisicao = new HttpRequestMessage(metodo, $"{_settings.UrlOficial}/{caminho}") { Content = conteudo };
        requisicao.Headers.TryAddWithoutValidation(CabecalhoChave, _settings.ApiKey);
        requisicao.Headers.TryAddWithoutValidation("User-Agent", AgenteUsuario);
        requisicao.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(tempoLimite);

        HttpResponseMessage resposta;
        try
        {
            resposta = await _http.SendAsync(requisicao, leitura, limite.Token);
        }
        // Cancelamento pedido por quem chamou passa direto; o resto (tempo esgotado ou rede) é falta de resposta
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw Falha(AsaasTipoErro.SemResposta, "O Asaas não respondeu.", null, ex.GetType().Name);
        }

        if (resposta.IsSuccessStatusCode) return resposta;

        using (resposta)
        {
            var codigo = (int)resposta.StatusCode;
            var (tipo, mensagem) = resposta.StatusCode switch
            {
                HttpStatusCode.BadRequest => (AsaasTipoErro.RequisicaoInvalida, "O Asaas recusou os dados enviados."),
                HttpStatusCode.Unauthorized => (AsaasTipoErro.ChaveRecusada, "O Asaas recusou a chave."),
                HttpStatusCode.Forbidden => (AsaasTipoErro.AcessoNegado, "O Asaas negou o acesso."),
                HttpStatusCode.TooManyRequests => (AsaasTipoErro.LimiteAtingido, "Limite de chamadas do Asaas atingido."),
                _ => (AsaasTipoErro.SemResposta, "O Asaas não respondeu como esperado.")
            };

            if (lerDescricaoDoErro && tipo == AsaasTipoErro.RequisicaoInvalida)
                mensagem = await LerDescricaoAsync(resposta, limite.Token) ?? mensagem;

            throw Falha(tipo, mensagem, codigo);
        }
    }

    private AsaasException Falha(AsaasTipoErro tipo, string mensagem, int? codigo, string? excecao = null)
    {
        _logger.LogWarning("Falha ao chamar o Asaas. Codigo={Codigo} Tipo={Tipo} Excecao={Excecao}", codigo, tipo, excecao);
        return new AsaasException(tipo, mensagem, codigo);
    }

    /// <summary>Formato de erro do Asaas: <c>{ "errors": [ { "code", "description" } ] }</c>. Nulo se o corpo não vier assim.</summary>
    private static async Task<string?> LerDescricaoAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        try
        {
            using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(cancellationToken));
            var descricoes = json.RootElement.GetProperty("errors").EnumerateArray()
                .Select(e => e.TryGetProperty("description", out var d) ? d.GetString() : null)
                .Where(d => !string.IsNullOrWhiteSpace(d));
            var texto = string.Join("\n", descricoes);
            return texto.Length == 0 ? null : texto;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or HttpRequestException or IOException or OperationCanceledException)
        {
            return null;
        }
    }
}
