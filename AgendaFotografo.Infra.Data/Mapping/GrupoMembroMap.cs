using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class GrupoMembroMap : BaseMap<GrupoMembro>
{
    protected override void ConfigureEntity(EntityTypeBuilder<GrupoMembro> builder)
    {
        builder.ToTable("GRUPOXMEMBRO");

        builder.Property(x => x.GXM_ASSINANTE_ID).IsRequired();
        builder.Property(x => x.GXM_GRUPO_ID).IsRequired();
        builder.Property(x => x.GXM_MEMBRO_ID).IsRequired();

        builder.HasOne(x => x.Assinante)
            .WithMany()
            .HasForeignKey(x => x.GXM_ASSINANTE_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Grupo)
            .WithMany()
            .HasForeignKey(x => x.GXM_GRUPO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Membro)
            .WithMany()
            .HasForeignKey(x => x.GXM_MEMBRO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.GXM_GRUPO_ID, x.GXM_MEMBRO_ID }).IsUnique();
        builder.HasIndex(x => new { x.GXM_ASSINANTE_ID, x.GXM_MEMBRO_ID });
    }
}
