using Microsoft.Extensions.Configuration;

namespace AgendaFotografo.CrossCutting.Services.Asaas;

/// <summary>
/// Configuração do Asaas (plano 31). Seção <c>Asaas</c>: <c>ApiKey</c> (sempre vazia no appsettings.json; User Secrets no computador e
/// <c>Asaas__ApiKey</c> no servidor) e <c>UrlBase</c> (vazia = Sandbox). Sem chave, o pagamento fica desligado. A conferência é feita aqui,
/// antes de qualquer chamada: com <see cref="ProblemaConfiguracao"/> preenchido, nada sai para o Asaas. A chave nunca vai a logs nem a respostas.
/// <c>WebhookToken</c> (plano 34) é o segredo que o Asaas manda nos avisos; mesma regra da chave: vazio no appsettings.json, nunca em logs.
/// <c>BloqueioLigado</c> (plano 35): liga o bloqueio por falta de pagamento; só <c>true</c> liga.
/// </summary>
public class AsaasSettings
{
    public const string UrlSandbox = "https://api-sandbox.asaas.com/v3";
    public const string UrlProducao = "https://api.asaas.com/v3";

    private const string PrefixoSandbox = "$aact_hmlg_";
    private const string PrefixoProducao = "$aact_prod_";

    private const string MsgEndereco = "O endereço do Asaas configurado não é válido.";
    private const string MsgChave = "A chave do Asaas está incompleta ou em formato inesperado. Confira se o $ do início foi mantido.";

    public AsaasSettings(string? apiKey, string? urlBase, string? webhookToken = null, string? bloqueioLigado = null)
    {
        BloqueioLigado = bool.TryParse(bloqueioLigado?.Trim(), out var ligado) && ligado;
        WebhookToken = (webhookToken ?? string.Empty).Trim();
        ApiKey = (apiKey ?? string.Empty).Trim();
        var url = (urlBase ?? string.Empty).Trim();
        UrlBase = url.Length == 0 ? UrlSandbox : url;
    }

    public string ApiKey { get; }
    public string UrlBase { get; }

    /// <summary>Token dos avisos (webhook). Só serve se <see cref="WebhookLigado"/>.</summary>
    public string WebhookToken { get; }

    public bool Ligado => ApiKey.Length > 0;

    /// <summary><c>Asaas:BloqueioLigado</c>. Só vale com <see cref="Ambiente"/> preenchido; vazio ou inválido = desligado.</summary>
    public bool BloqueioLigado { get; }

    /// <summary>
    /// Motivo (sem o valor) pelo qual o token configurado não serve: 32 a 255 caracteres ASCII sem espaços e diferente da chave.
    /// Nulo quando está vazio (não configurado) ou está certo.
    /// </summary>
    public string? ProblemaWebhookToken
    {
        get
        {
            if (WebhookToken.Length == 0) return null;
            if (WebhookToken.Length is < 32 or > 255) return "O token dos avisos precisa ter de 32 a 255 caracteres.";
            if (WebhookToken.Any(c => c is <= ' ' or > '~')) return "O token dos avisos não pode ter espaço, quebra de linha nem acento.";
            return string.Equals(WebhookToken, ApiKey, StringComparison.Ordinal) ? "O token dos avisos não pode ser igual à chave do Asaas." : null;
        }
    }

    /// <summary>O endpoint dos avisos só existe com o pagamento ligado e válido e o token configurado e válido.</summary>
    public bool WebhookLigado => Ambiente is not null && WebhookToken.Length > 0 && ProblemaWebhookToken is null;

    /// <summary>Endereço oficial do <see cref="UrlBase"/> (com ou sem barra no fim); nulo se não for um dos dois. Só ele recebe a chave.</summary>
    public string? UrlOficial
    {
        get
        {
            var url = UrlBase.EndsWith('/') ? UrlBase[..^1] : UrlBase;
            if (string.Equals(url, UrlSandbox, StringComparison.OrdinalIgnoreCase)) return UrlSandbox;
            if (string.Equals(url, UrlProducao, StringComparison.OrdinalIgnoreCase)) return UrlProducao;
            return null;
        }
    }

    /// <summary>Ambiente em uso; nulo quando o pagamento está desligado ou a configuração é inválida.</summary>
    public AmbienteAsaas? Ambiente => Ligado && ProblemaConfiguracao is null ? AmbienteDoEndereco() : null;

    /// <summary>Motivo pronto para a tela (sem valores da configuração). Nulo quando está desligado ou está tudo certo.</summary>
    public string? ProblemaConfiguracao
    {
        get
        {
            if (!Ligado) return null;
            if (UrlOficial is null) return MsgEndereco;

            var ambienteDaChave = AmbienteDaChave();
            if (ambienteDaChave is null) return MsgChave;

            var ambienteDoEndereco = AmbienteDoEndereco();
            return ambienteDaChave == ambienteDoEndereco
                ? null
                : $"A chave é de {Nome(ambienteDaChave.Value)}, mas o endereço é de {Nome(ambienteDoEndereco)}. Use os dois do mesmo ambiente.";
        }
    }

    public static string Nome(AmbienteAsaas ambiente) => ambiente == AmbienteAsaas.Producao ? "Produção" : "Sandbox";

    public static AsaasSettings Ler(IConfiguration configuration) =>
        new(configuration["Asaas:ApiKey"], configuration["Asaas:UrlBase"], configuration["Asaas:WebhookToken"],
            configuration["Asaas:BloqueioLigado"]);

    private AmbienteAsaas AmbienteDoEndereco() => UrlOficial == UrlProducao ? AmbienteAsaas.Producao : AmbienteAsaas.Sandbox;

    /// <summary>Pelo prefixo da chave. Nulo se o prefixo é desconhecido, se não há nada depois dele ou se há espaço, quebra de linha ou caractere fora do ASCII.</summary>
    private AmbienteAsaas? AmbienteDaChave()
    {
        if (ApiKey.Any(c => c is <= ' ' or > '~')) return null;
        if (ApiKey.StartsWith(PrefixoSandbox, StringComparison.Ordinal) && ApiKey.Length > PrefixoSandbox.Length) return AmbienteAsaas.Sandbox;
        if (ApiKey.StartsWith(PrefixoProducao, StringComparison.Ordinal) && ApiKey.Length > PrefixoProducao.Length) return AmbienteAsaas.Producao;
        return null;
    }
}
