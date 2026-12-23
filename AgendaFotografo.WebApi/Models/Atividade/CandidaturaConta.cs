namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>
/// Candidatura atribuída à conta candidata (plano 29), só uso interno do serviço de atividade. Nunca traz documento, nome nem e-mail.
/// </summary>
public class CandidaturaConta
{
    /// <summary>Id do assinante (conta) que se candidatou, deduzido pelo documento do membro.</summary>
    public Guid ContaId { get; set; }
    public Guid CandidaturaId { get; set; }
    public Guid EventoId { get; set; }
    public DateTime? CreatedAt { get; set; }
}
