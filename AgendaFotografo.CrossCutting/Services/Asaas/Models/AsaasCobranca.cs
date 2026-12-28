namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>Da cobrança devolvida pelo Asaas, só o que a API usa (plano 34).</summary>
public class AsaasCobranca
{
    public string? Id { get; set; }

    /// <summary>Ex.: <c>PENDING</c>, <c>CONFIRMED</c>, <c>OVERDUE</c>, <c>REFUNDED</c>; quem chama trata os desconhecidos.</summary>
    public string? Status { get; set; }

    /// <summary>Vencimento, sem hora ("AAAA-MM-DD").</summary>
    public DateOnly? DueDate { get; set; }

    public string? Subscription { get; set; }
    public bool Deleted { get; set; }

    public decimal? Value { get; set; }

    /// <summary>Página da fatura (plano 36). Só pode sair da API depois de <c>AsaasClient.LinkDoAsaasValido</c>.</summary>
    public string? InvoiceUrl { get; set; }
}

/// <summary>Resposta de <c>GET payments</c>.</summary>
public class AsaasCobrancaLista
{
    public bool? HasMore { get; set; }
    public List<AsaasCobranca>? Data { get; set; }
}
