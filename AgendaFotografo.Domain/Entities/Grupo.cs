namespace AgendaFotografo.Domain.Entities;

/// <summary>Grupo da equipe do assinante (ex.: CrossFit, Noturna), usado para liberar vagas de candidatura (plano 25).</summary>
public class Grupo : BaseEntity
{
    public Guid GRU_ASSINANTE_ID { get; set; }
    public Assinante? Assinante { get; set; }

    public string GRU_NOME { get; set; } = string.Empty;
    public bool GRU_ATIVO { get; set; } = true;
}
