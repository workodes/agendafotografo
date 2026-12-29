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
/// automático e sem os logs do HttpClient (o endereço traz códigos do Asaas). Nenhuma repetição automática. Todo erro vira <see cref="AsaasException"/>
/// num ponto único. Log só com o código HTTP e o tipo do erro: nunca a chave, os cabeçalhos ou o corpo da resposta.
/// </summary>
public class AsaasClient(HttpClient http, AsaasSettings settings, ILogger<AsaasClient> logger)
{
    public const string CabecalhoChave = "access_token";
    public const string AgenteUsuario = "quemclica";
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan TempoLimiteVerificacao = TimeSpan.FromSeconds(10);

    /// <summary>Limite de cada chamada de cliente (plano 32), de Checkout e de assinatura (plano 33), já com a leitura do corpo. Sem repetição automática.</summary>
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
        var lista = await EnviarJsonAsync<AsaasClienteLista>(HttpMethod.Get,
            $"customers?externalReference={Uri.EscapeDataString(externalReference)}&limit=100", null, cancellationToken);
        return lista.Data ?? throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null);
    }

    /// <summary>Cria o cliente e devolve o código <c>cus_...</c>. <see cref="AsaasTipoErro.SemResposta"/> = pode ou não ter sido criado.</summary>
    public async Task<string> CriarClienteAsync(AsaasClienteDados dados, CancellationToken cancellationToken)
    {
        var cliente = await EnviarJsonAsync<AsaasCliente>(HttpMethod.Post, "customers", dados, cancellationToken);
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
            cliente = await EnviarJsonAsync<AsaasCliente>(HttpMethod.Put, $"customers/{Uri.EscapeDataString(codigo)}", dados,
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
            var cliente = await EnviarJsonAsync<AsaasCliente>(HttpMethod.Get, $"customers/{Uri.EscapeDataString(codigo)}", null,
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

    /// <summary>
    /// Cria o Checkout (plano 33) e devolve o código e o link. Link ausente, longo demais ou fora do endereço do Asaas do ambiente em uso é
    /// falha (<see cref="AsaasTipoErro.SemResposta"/>): nada deve ser gravado. Sem repetição: o Checkout perdido expira sozinho.
    /// </summary>
    public async Task<AsaasCheckout> CriarCheckoutAsync(AsaasCheckoutDados dados, CancellationToken cancellationToken)
    {
        var checkout = await EnviarJsonAsync<AsaasCheckout>(HttpMethod.Post, "checkouts", dados, cancellationToken);
        ConferirCodigo(checkout.Id);
        if (!LinkDoAsaasValido(checkout.Link))
            throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null, "LinkInvalido");
        return checkout;
    }

    /// <summary>
    /// Cancela o Checkout (plano 33). Só termina sem exceção quando a resposta confirma que ele está fechado (<c>CANCELED</c> ou
    /// <c>EXPIRED</c>); qualquer outra coisa é falha, e quem chama não pode considerar o Checkout encerrado.
    /// </summary>
    public async Task CancelarCheckoutAsync(string codigo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var checkout = await EnviarJsonAsync<AsaasCheckout>(HttpMethod.Post, $"checkouts/{Uri.EscapeDataString(codigo)}/cancel",
            new object(), cancellationToken);
        if (checkout.Status is not ("CANCELED" or "EXPIRED"))
            throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null, "CancelamentoSemConfirmacao");
    }

    /// <summary>
    /// Assinaturas do cliente, inclusive as removidas (plano 33). Lista incompleta (<c>hasMore</c>) é falha. Cliente inexistente no Asaas
    /// devolve lista vazia, sem erro: vazia, sozinha, não prova que não há assinatura.
    /// </summary>
    public async Task<IReadOnlyList<AsaasAssinatura>> ListarAssinaturasAsync(string cliente, CancellationToken cancellationToken)
    {
        // Sem o filtro, viriam as assinaturas de todas as contas
        ArgumentException.ThrowIfNullOrWhiteSpace(cliente);
        var lista = await EnviarJsonAsync<AsaasAssinaturaLista>(HttpMethod.Get,
            $"subscriptions?customer={Uri.EscapeDataString(cliente)}&includeDeleted=true&limit=100", null, cancellationToken);

        if (lista.HasMore != false || lista.Data is null || lista.Data.Any(a => string.IsNullOrWhiteSpace(a?.Id) || a.Id.Length > 50))
            throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null, "ListaIncompleta");
        return lista.Data;
    }

    /// <summary>
    /// Uma assinatura pelo código (plano 33), inclusive a removida. 404 = <see cref="AsaasTipoErro.NaoEncontrado"/>.
    /// </summary>
    public async Task<AsaasAssinatura> ObterAssinaturaAsync(string codigo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        var assinatura = await EnviarJsonAsync<AsaasAssinatura>(HttpMethod.Get, $"subscriptions/{Uri.EscapeDataString(codigo)}", null,
            cancellationToken);
        ConferirCodigo(assinatura.Id);
        return assinatura;
    }

    /// <summary>
    /// Remove a assinatura (plano 36). Sem repetição, e a resposta não é usada: remoção e falta de resposta se confirmam com
    /// <see cref="ObterAssinaturaAsync"/> (<c>Deleted</c>). Repetir numa já removida também responde 200.
    /// </summary>
    public async Task RemoverAssinaturaAsync(string codigo, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        using var resposta = await EnviarAsync(HttpMethod.Delete, $"subscriptions/{Uri.EscapeDataString(codigo)}", null,
            TempoLimiteCliente, HttpCompletionOption.ResponseContentRead, lerDescricaoDoErro: false, cancellationToken);
    }

    /// <summary>
    /// Cobranças de uma assinatura (plano 34), inclusive as de uma removida. Até 100 (mais de 8 anos de mensalidades): lista incompleta
    /// (<c>hasMore</c>), item incompleto ou de outra assinatura é falha.
    /// </summary>
    public async Task<IReadOnlyList<AsaasCobranca>> ListarCobrancasAsync(string assinatura, CancellationToken cancellationToken)
    {
        // Sem o filtro, viriam as cobranças de todas as contas
        ArgumentException.ThrowIfNullOrWhiteSpace(assinatura);
        var lista = await EnviarJsonAsync<AsaasCobrancaLista>(HttpMethod.Get,
            $"payments?subscription={Uri.EscapeDataString(assinatura)}&limit=100", null, cancellationToken);

        if (lista.HasMore != false || lista.Data is null || lista.Data.Any(c => c is null || string.IsNullOrWhiteSpace(c.Id)
                || string.IsNullOrWhiteSpace(c.Status) || c.DueDate is null || c.Subscription != assinatura))
            throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null, "ListaIncompleta");
        return lista.Data;
    }

    /// <summary>
    /// Vale para o link do Checkout e para o da fatura (plano 36). Só <c>https</c>, na porta padrão, sem usuário e com o host exato do ambiente em uso. Espaço, barra invertida ou caractere fora do
    /// ASCII recusam o link, porque o navegador pode lê-lo de outro jeito. 500 é o tamanho da coluna <c>ASN_CHECKOUT_LINK</c>.
    /// </summary>
    public bool LinkDoAsaasValido(string? link)
    {
        if (link is null || link.Length > 500 || link.Any(c => c is <= ' ' or > '~' or '\\')) return false;
        if (!link.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || !uri.IsDefaultPort || uri.UserInfo.Length > 0) return false;

        return _settings.Ambiente switch
        {
            AmbienteAsaas.Sandbox => uri.Host == "sandbox.asaas.com",
            AmbienteAsaas.Producao => uri.Host is "asaas.com" or "www.asaas.com",
            _ => false
        };
    }

    private string ConferirCodigo(string? codigo) =>
        !string.IsNullOrWhiteSpace(codigo) && codigo.Length <= 50
            ? codigo
            : throw Falha(AsaasTipoErro.SemResposta, MsgRespostaIlegivel, null);

    private async Task<T> EnviarJsonAsync<T>(HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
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
