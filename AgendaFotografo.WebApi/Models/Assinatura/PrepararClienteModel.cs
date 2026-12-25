namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Entrada de <c>POST Assinatura/PrepararCliente</c> (plano 32).</summary>
public class PrepararClienteModel
{
    /// <summary>Usado só se a conta não tiver documento.</summary>
    public string? ASS_CPF_CNPJ { get; set; }
}
