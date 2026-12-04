namespace AgendaFotografo.Domain.Entities;

/// <summary>Membro da equipe dentro de um grupo (plano 25).</summary>
public class GrupoMembro : BaseEntity
{
    public Guid GXM_ASSINANTE_ID { get; set; }
    public Assinante? Assinante { get; set; }

    public Guid GXM_GRUPO_ID { get; set; }
    public Grupo? Grupo { get; set; }

    public Guid GXM_MEMBRO_ID { get; set; }
    public Membro? Membro { get; set; }
}
