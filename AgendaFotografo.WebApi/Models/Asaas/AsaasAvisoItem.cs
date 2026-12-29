namespace AgendaFotografo.WebApi.Models.Asaas;

/// <summary>Um aviso do Asaas com erro ou pendente (plano 37). Nenhum código do Asaas.</summary>
public class AsaasAvisoItem
{
    public DateTime? RecebidoEm { get; set; }

    /// <summary>Nome do evento do Asaas (ex.: "PAYMENT_CONFIRMED"); pode vir vazio.</summary>
    public string Tipo { get; set; } = string.Empty;

    /// <summary>Nulos quando a conta não é conhecida.</summary>
    public Guid? AssinanteId { get; set; }
    public string? AssinanteNome { get; set; }

    public SituacaoAviso Situacao { get; set; }
    public DateTime? ProximaTentativa { get; set; }
}
