namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>
/// Corpo de <c>POST checkouts</c> (plano 33): assinatura mensal no cartão para um cliente já cadastrado. Só se monta por
/// <see cref="Assinatura"/>; <c>customerData</c> e <c>endDate</c> nunca são enviados. Contém códigos e valor: nunca logar.
/// </summary>
public class AsaasCheckoutDados
{
    public const int MinutosParaExpirar = 60;
    public const string NomeItem = "Assinatura quemclica";

    /// <summary>Limites do Asaas para o item.</summary>
    public const int LimiteNomeItem = 30;
    public const int LimiteDescricaoItem = 150;

    private AsaasCheckoutDados() { }

    public IReadOnlyList<string> BillingTypes { get; private init; } = ["CREDIT_CARD"];
    public IReadOnlyList<string> ChargeTypes { get; private init; } = ["RECURRENT"];
    public int MinutesToExpire { get; private init; } = MinutosParaExpirar;

    /// <summary>Código <c>cus_...</c> do cliente.</summary>
    public string Customer { get; private init; } = string.Empty;

    /// <summary>Id do assinante.</summary>
    public string ExternalReference { get; private init; } = string.Empty;

    public IReadOnlyList<AsaasCheckoutItem> Items { get; private init; } = [];
    public AsaasCheckoutAssinatura Subscription { get; private init; } = new();
    public AsaasCheckoutRetorno Callback { get; private init; } = new();

    /// <param name="urlSistema">Endereço do site, de onde saem as três URLs de retorno.</param>
    public static AsaasCheckoutDados Assinatura(string customer, Guid assinanteId, string planoNome, decimal valor,
        DateOnly primeiraCobranca, string urlSistema)
    {
        // Sem cliente, o Asaas pediria os dados na página e criaria outro cadastro
        ArgumentException.ThrowIfNullOrWhiteSpace(customer);
        ArgumentException.ThrowIfNullOrWhiteSpace(urlSistema);

        var tela = $"{urlSistema.TrimEnd('/')}/assinante/assinatura?retorno=";
        return new AsaasCheckoutDados
        {
            Customer = customer,
            ExternalReference = assinanteId.ToString(),
            Items =
            [
                new AsaasCheckoutItem
                {
                    Name = Limitar(NomeItem, LimiteNomeItem),
                    Description = Limitar($"Plano {planoNome}", LimiteDescricaoItem),
                    Value = valor
                }
            ],
            Subscription = new AsaasCheckoutAssinatura { NextDueDate = primeiraCobranca },
            Callback = new AsaasCheckoutRetorno
            {
                SuccessUrl = tela + "sucesso",
                CancelUrl = tela + "cancelado",
                ExpiredUrl = tela + "expirado"
            }
        };
    }

    /// <summary>Corta no limite sem partir um par substituto (emoji) ao meio.</summary>
    private static string Limitar(string texto, int limite)
    {
        if (texto.Length <= limite) return texto;
        return texto[..(char.IsHighSurrogate(texto[limite - 1]) ? limite - 1 : limite)];
    }
}

public class AsaasCheckoutItem
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int Quantity { get; init; } = 1;
    public decimal Value { get; init; }
}

public class AsaasCheckoutAssinatura
{
    public string Cycle { get; init; } = "MONTHLY";

    /// <summary>Primeira cobrança; vai como "AAAA-MM-DD".</summary>
    public DateOnly NextDueDate { get; init; }
}

public class AsaasCheckoutRetorno
{
    public string SuccessUrl { get; init; } = string.Empty;
    public string CancelUrl { get; init; } = string.Empty;
    public string ExpiredUrl { get; init; } = string.Empty;
}

/// <summary>Do Checkout devolvido pelo Asaas, só o que a API usa. O link é o devolvido, sem montar endereço.</summary>
public class AsaasCheckout
{
    public string? Id { get; set; }
    public string? Link { get; set; }
    public string? Status { get; set; }
}
