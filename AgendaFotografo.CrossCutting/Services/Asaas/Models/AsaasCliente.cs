namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>Do cliente devolvido pelo Asaas, só o que a API usa (plano 32). O resto da resposta não é lido.</summary>
public class AsaasCliente
{
    public string? Id { get; set; }
    public string? ExternalReference { get; set; }
    public bool Deleted { get; set; }
}

/// <summary>Resposta de <c>GET customers</c>.</summary>
public class AsaasClienteLista
{
    public List<AsaasCliente>? Data { get; set; }
}
