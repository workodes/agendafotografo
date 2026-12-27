using System.Globalization;
using System.Text.Json;
using AgendaFotografo.Domain.Entities;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>
/// Lê do corpo de um aviso do Asaas (plano 34) só o código, o tipo, a data e o cliente. O resto do conteúdo (inclusive dados de cartão) é
/// descartado aqui; campo desconhecido é ignorado.
/// </summary>
public static class AsaasAvisoLeitura
{
    private const int TamanhoCodigo = 150;
    private const int TamanhoTipo = 80;
    private const int TamanhoCliente = 50;

    /// <summary>Objetos do aviso que podem trazer o cliente.</summary>
    private static readonly string[] ComCliente = ["payment", "subscription", "checkout"];

    /// <summary>
    /// Aviso pronto para gravar, ou nulo quando o corpo é ilegível, não tem código ou o código não cabe na coluna.
    /// </summary>
    public static AsaasEvento? Ler(Stream corpo)
    {
        try
        {
            using var documento = JsonDocument.Parse(corpo);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object) return null;

            var codigo = Texto(raiz, "id");
            if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > TamanhoCodigo) return null;

            var tipo = Texto(raiz, "event") ?? string.Empty;

            return new AsaasEvento
            {
                AEV_CODIGO = codigo,
                AEV_TIPO = tipo.Length > TamanhoTipo ? tipo[..TamanhoTipo] : tipo,
                AEV_CLIENTE = Cliente(raiz),
                AEV_DATA = DateTime.TryParseExact(Texto(raiz, "dateCreated"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var data) ? data : null
            };
        }
        // InvalidOperationException: texto com escape Unicode inválido
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string? Cliente(JsonElement raiz)
    {
        foreach (var nome in ComCliente)
        {
            if (!raiz.TryGetProperty(nome, out var objeto) || objeto.ValueKind != JsonValueKind.Object) continue;
            var cliente = Texto(objeto, "customer");
            if (!string.IsNullOrWhiteSpace(cliente) && cliente.Length <= TamanhoCliente) return cliente;
        }
        return null;
    }

    private static string? Texto(JsonElement objeto, string propriedade) =>
        objeto.TryGetProperty(propriedade, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
}
