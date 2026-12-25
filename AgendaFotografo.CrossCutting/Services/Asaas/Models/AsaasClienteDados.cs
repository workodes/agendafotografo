namespace AgendaFotografo.CrossCutting.Services.Asaas.Models;

/// <summary>
/// Dados enviados ao Asaas ao criar ou atualizar um cliente (plano 32). Propriedade nula não vai no JSON. São dados pessoais: nunca logar.
/// </summary>
public class AsaasClienteDados
{
    public string Name { get; set; } = string.Empty;
    public string? CpfCnpj { get; set; }
    public string Email { get; set; } = string.Empty;

    /// <summary>Só celular (11 dígitos); telefone fixo não é enviado.</summary>
    public string? MobilePhone { get; set; }

    /// <summary>Id do assinante. É o único dado usado na busca.</summary>
    public string ExternalReference { get; set; } = string.Empty;

    /// <summary>Os avisos do Asaas ao cliente ficam sempre desligados.</summary>
    public bool NotificationDisabled { get; set; } = true;
}
