namespace AgendaFotografo.Domain.Entities;

/// <summary>Grupo liberado para se candidatar a um evento (plano 25).</summary>
public class EventoGrupo : BaseEntity
{
    public Guid EXG_ASSINANTE_ID { get; set; }
    public Assinante? Assinante { get; set; }

    public Guid EXG_EVENTO_ID { get; set; }
    public Evento? Evento { get; set; }

    public Guid EXG_GRUPO_ID { get; set; }
    public Grupo? Grupo { get; set; }
}
