namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Resposta de <c>POST Assinatura/PrepararCliente</c>. O código do cliente no Asaas não sai na API.</summary>
public class PrepararClienteResponse
{
    public string Mensagem { get; set; } = string.Empty;
}
