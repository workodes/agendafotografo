using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class GrupoMap : BaseMap<Grupo>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Grupo> builder)
    {
        builder.ToTable("GRUPOS");

        builder.Property(x => x.GRU_ASSINANTE_ID).IsRequired();
        builder.Property(x => x.GRU_NOME).IsRequired().HasMaxLength(60);
        builder.Property(x => x.GRU_ATIVO).IsRequired();

        builder.HasOne(x => x.Assinante)
            .WithMany()
            .HasForeignKey(x => x.GRU_ASSINANTE_ID)
            .OnDelete(DeleteBehavior.Restrict);

        // Único por assinante (a API também checa)
        builder.HasIndex(x => new { x.GRU_ASSINANTE_ID, x.GRU_NOME }).IsUnique();
    }
}
