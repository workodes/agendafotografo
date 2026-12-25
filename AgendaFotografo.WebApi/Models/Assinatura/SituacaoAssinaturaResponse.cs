namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Resposta de <c>GET Assinatura/Situacao</c> (plano 32). Nomes C# exatos no JSON.</summary>
public class SituacaoAssinaturaResponse
{
    public bool Disponivel { get; set; }

    /// <summary>Motivo, quando não disponível.</summary>
    public string? Mensagem { get; set; }
    public string? PlanoNome { get; set; }
    public decimal PlanoValor { get; set; }

    /// <summary>Conta sem CPF/CNPJ.</summary>
    public bool PrecisaDocumento { get; set; }
}
