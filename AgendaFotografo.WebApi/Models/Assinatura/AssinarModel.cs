namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>
/// Dados para assinar (plano 33), todos opcionais no formato. Telefone e endereço são só repassados ao Asaas: nunca gravar, devolver nem logar.
/// </summary>
public class AssinarModel
{
    /// <summary>Usado só se a conta não tiver documento.</summary>
    public string? ASS_CPF_CNPJ { get; set; }

    /// <summary>DDD e número; usado só se a conta não tiver telefone.</summary>
    public string? Telefone { get; set; }

    public string? Cep { get; set; }
    public string? Endereco { get; set; }
    public string? Numero { get; set; }
    public string? Complemento { get; set; }
    public string? Bairro { get; set; }
}
