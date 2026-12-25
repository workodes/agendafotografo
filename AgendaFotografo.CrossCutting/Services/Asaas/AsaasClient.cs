using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgendaFotografo.CrossCutting.Services.Asaas.Models;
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

    /// <summary>Limite de cada chamada de cliente (plano 32), já com a leitura do corpo. Sem repetição automática.</summary>
    public TimeSpan TempoLimiteCliente { get; init; } = TimeSpan.FromSeconds(15);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _http = http;
    private readonly AsaasSettings _settings = settings;
    private readonly ILogger<AsaasClient> _logger = logger;

    private const string MsgNaoEncontrado = "O registro não existe no Asaas.";
    private const string MsgRespostaIlegivel = "O Asaas não respondeu como esperado.";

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
    /// Clientes com esta <c>externalReference</c> (plano 32). A busca usa só ela: documento e e-mail nunca vão no endereço. Quem chama confere
    /// a referência e <c>Deleted</c> de cada item.
    /// </summary>
    public async Task<IReadOnlyList<AsaasCliente>> BuscarClientesAsync(string externalReference, CancellationToken cancellationToken)
    {
        var lista = await EnviarClienteAsync<AsaasClienteLista>(HttpMethod.Get,
            $"customers?externalReference={Uri.EscapeDataString(externalReference)}&limit=100", null, cancellationToken);
        return lista.Data ?? throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null);
    }

    /// <summary>Cria o cliente e devolve o código <c>cus_...</c>. <see cref="AsaasTipoErro.SemResposta"/> = pode ou não ter sido criado.</summary>
    public async Task<string> CriarClienteAsync(AsaasClienteDados dados, CancellationToken cancellationToken)
    {
        var cliente = await EnviarClienteAsync<AsaasCliente>(HttpMethod.Post, "customers", dados, cancellationToken);
        return ConferirCodigo(cliente.Id);
    }

    /// <summary>
    /// Atualiza o cliente. 404 ou cliente excluído = <see cref="AsaasTipoErro.NaoEncontrado"/>. Um cliente excluído responde <b>400</b> à
    /// atualização, como um dado recusado: por isso, depois de um 400, o cliente é consultado (<see cref="ConfirmarRecusaAsync"/>).
    /// </summary>
    public async Task AtualizarClienteAsync(string codigo, AsaasClienteDados dados, CancellationToken cancellationToken)
    {
        AsaasCliente cliente;
        try
        {
            cliente = await EnviarClienteAsync<AsaasCliente>(HttpMethod.Put, $"customers/{Uri.EscapeDataString(codigo)}", dados,
                cancellationToken);
        }
        catch (AsaasException ex) when (ex.Tipo == AsaasTipoErro.RequisicaoInvalida)
        {
            throw await ConfirmarRecusaAsync(codigo, ex, cancellationToken);
        }

        ConferirCodigo(cliente.Id);
        if (cliente.Deleted)
            throw Falha(AsaasTipoErro.NaoEncontrado, MsgNaoEncontrado, null);
    }

    /// <summary>
    /// Decide o que foi um 400 na atualização, sem olhar a <c>description</c>: 404 ou <c>deleted</c> na consulta = cliente inexistente;
    /// cliente existente ou consulta sem resposta conclusiva = continua a recusa original (na dúvida, nunca se cria outro cliente). A exceção
    /// leva o código HTTP da atualização e o da consulta.
    /// </summary>
    private async Task<AsaasException> ConfirmarRecusaAsync(string codigo, AsaasException recusa, CancellationToken cancellationToken)
    {
        bool inexistente;
        int? consulta;
        try
        {
            var cliente = await EnviarClienteAsync<AsaasCliente>(HttpMethod.Get, $"customers/{Uri.EscapeDataString(codigo)}", null,
                cancellationToken);
            (inexistente, consulta) = (cliente.Deleted, (int)HttpStatusCode.OK);
        }
        catch (AsaasException ex)
        {
            (inexistente, consulta) = (ex.Tipo == AsaasTipoErro.NaoEncontrado, ex.CodigoHttp);
        }

        return new AsaasException(
            inexistente ? AsaasTipoErro.NaoEncontrado : recusa.Tipo,
            inexistente ? MsgNaoEncontrado : recusa.Message,
            recusa.CodigoHttp) { CodigoConsulta = consulta };
    }

    private string ConferirCodigo(string? codigo) =>
        !string.IsNullOrWhiteSpace(codigo) && codigo.Length <= 50
            ? codigo
            : throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null);

    private async Task<T> EnviarClienteAsync<T>(HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
        where T : class
    {
        using var conteudo = corpo is null
            ? null
            : new StringContent(JsonSerializer.Serialize(corpo, Json), Encoding.UTF8, "application/json");

        // ResponseContentRead: o limite de tempo vale também para a leitura do corpo, que já volta em memória
        using var resposta = await EnviarAsync(metodo, caminho, conteudo, TempoLimiteCliente,
            HttpCompletionOption.ResponseContentRead, lerDescricaoDoErro: true, cancellationToken);
        try
        {
            return JsonSerializer.Deserialize<T>(await resposta.Content.ReadAsStringAsync(cancellationToken), Json)
                ?? throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, (int)resposta.StatusCode);
        }
        // O corpo nunca vai ao log: só o nome da exceção
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
        {
            throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, (int)resposta.StatusCode, ex.GetType().Name);
        }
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
                HttpStatusCode.NotFound => (AsaasTipoErro.NaoEncontrado, MsgNaoEncontrado),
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
