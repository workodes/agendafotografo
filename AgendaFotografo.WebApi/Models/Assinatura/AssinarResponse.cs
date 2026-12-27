namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Resposta de <c>POST Assinatura/Assinar</c> (plano 33): a página de pagamento do Asaas. Nunca logar o link.</summary>
public class AssinarResponse
{
    public string Link { get; set; } = string.Empty;
}
