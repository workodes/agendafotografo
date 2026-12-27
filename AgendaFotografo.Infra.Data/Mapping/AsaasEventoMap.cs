using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class AsaasEventoMap : BaseMap<AsaasEvento>
{
    protected override void ConfigureEntity(EntityTypeBuilder<AsaasEvento> builder)
    {
        builder.ToTable("ASAASEVENTOS");

        builder.Property(x => x.AEV_CODIGO).IsRequired().HasMaxLength(150);
        builder.Property(x => x.AEV_TIPO).IsRequired().HasMaxLength(80);
        builder.Property(x => x.AEV_CLIENTE).HasMaxLength(50);
        builder.Property(x => x.AEV_DATA).HasColumnType("datetime");
        builder.Property(x => x.AEV_PROCESSADO_EM).HasColumnType("datetime");
        builder.Property(x => x.AEV_TENTATIVAS).IsRequired();
        builder.Property(x => x.AEV_PROXIMA_TENTATIVA).HasColumnType("datetime");
        builder.Property(x => x.AEV_ERRO).HasMaxLength(60);

        builder.HasIndex(x => x.AEV_CODIGO).IsUnique();
        // Fila do processamento: pendentes (processado nulo) com a próxima tentativa vencida
        builder.HasIndex(x => new { x.AEV_PROCESSADO_EM, x.AEV_PROXIMA_TENTATIVA });
    }
}
