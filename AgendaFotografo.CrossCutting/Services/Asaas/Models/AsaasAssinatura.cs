namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>
/// Da assinatura devolvida pelo Asaas, só o que a API usa (plano 33). O <c>nextDueDate</c> da resposta não é lido: já é a segunda cobrança.
/// A removida volta com <c>INACTIVE</c>: conferir <see cref="Deleted"/> antes de <see cref="Status"/>.
/// </summary>
public class AsaasAssinatura
{
    public string? Id { get; set; }

    /// <summary><c>ACTIVE</c>, <c>EXPIRED</c> ou <c>INACTIVE</c>; quem chama trata os desconhecidos.</summary>
    public string? Status { get; set; }

    public bool Deleted { get; set; }
    public string? Customer { get; set; }
    public string? CheckoutSession { get; set; }
    public decimal? Value { get; set; }
}

/// <summary>Resposta de <c>GET subscriptions</c>.</summary>
public class AsaasAssinaturaLista
{
    public bool? HasMore { get; set; }
    public List<AsaasAssinatura>? Data { get; set; }
}
