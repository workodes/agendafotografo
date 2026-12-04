using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class EventoCandidaturaMap : BaseMap<EventoCandidatura>
{
    protected override void ConfigureEntity(EntityTypeBuilder<EventoCandidatura> builder)
    {
        builder.ToTable("EVENTOCANDIDATURAS");

        builder.Property(x => x.ECA_ASSINANTE_ID).IsRequired();
        builder.Property(x => x.ECA_EVENTO_ID).IsRequired();
        builder.Property(x => x.ECA_MEMBRO_ID).IsRequired();
        builder.Property(x => x.ECA_STATUS).IsRequired();

        builder.HasOne(x => x.Assinante)
            .WithMany()
            .HasForeignKey(x => x.ECA_ASSINANTE_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Evento)
            .WithMany()
            .HasForeignKey(x => x.ECA_EVENTO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Membro)
            .WithMany()
            .HasForeignKey(x => x.ECA_MEMBRO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        // Uma candidatura por membro e evento (barra também o clique duplo)
        builder.HasIndex(x => new { x.ECA_EVENTO_ID, x.ECA_MEMBRO_ID }).IsUnique();
        builder.HasIndex(x => new { x.ECA_ASSINANTE_ID, x.ECA_STATUS });
    }
}
