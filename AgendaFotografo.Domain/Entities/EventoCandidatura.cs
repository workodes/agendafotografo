using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.Domain.Entities;

/// <summary>Candidatura de um membro da equipe a um evento (plano 25). Não grava a conta nem o documento de quem se candidatou.</summary>
public class EventoCandidatura : BaseEntity
{
    public Guid ECA_ASSINANTE_ID { get; set; }
    public Assinante? Assinante { get; set; }

    public Guid ECA_EVENTO_ID { get; set; }
    public Evento? Evento { get; set; }

    public Guid ECA_MEMBRO_ID { get; set; }
    public Membro? Membro { get; set; }

    public StatusCandidatura ECA_STATUS { get; set; } = StatusCandidatura.Aguardando;
}
