namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>
/// Dados enviados ao Asaas ao criar ou atualizar um cliente (plano 32). Propriedade nula não vai no JSON. São dados pessoais: nunca logar.
/// </summary>
public class AsaasClienteDados
{
    public string Name { get; set; } = string.Empty;
    public string? CpfCnpj { get; set; }
    public string Email { get; set; } = string.Empty;

    /// <summary>Celular (11 dígitos).</summary>
    public string? MobilePhone { get; set; }

    /// <summary>Telefone fixo (10 dígitos).</summary>
    public string? Phone { get; set; }

    // Endereço (plano 33): só vai quando a pessoa assina. Nulo fica fora do pedido e o Asaas mantém o que tem
    public string? PostalCode { get; set; }
    public string? Address { get; set; }
    public string? AddressNumber { get; set; }

    /// <summary>Junto do endereço vai sempre (texto vazio apaga o de um endereço antigo).</summary>
    public string? Complement { get; set; }

    /// <summary>Bairro. A cidade sai do CEP.</summary>
    public string? Province { get; set; }

    /// <summary>Id do assinante. É o único dado usado na busca.</summary>
    public string ExternalReference { get; set; } = string.Empty;

    /// <summary>Os avisos do Asaas ao cliente ficam sempre desligados.</summary>
    public bool NotificationDisabled { get; set; } = true;
}
