using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class EventoGrupoMap : BaseMap<EventoGrupo>
{
    protected override void ConfigureEntity(EntityTypeBuilder<EventoGrupo> builder)
    {
        builder.ToTable("EVENTOXGRUPO");

        builder.Property(x => x.EXG_ASSINANTE_ID).IsRequired();
        builder.Property(x => x.EXG_EVENTO_ID).IsRequired();
        builder.Property(x => x.EXG_GRUPO_ID).IsRequired();

        builder.HasOne(x => x.Assinante)
            .WithMany()
            .HasForeignKey(x => x.EXG_ASSINANTE_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Evento)
            .WithMany()
            .HasForeignKey(x => x.EXG_EVENTO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Grupo)
            .WithMany()
            .HasForeignKey(x => x.EXG_GRUPO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EXG_EVENTO_ID, x.EXG_GRUPO_ID }).IsUnique();
    }
}
