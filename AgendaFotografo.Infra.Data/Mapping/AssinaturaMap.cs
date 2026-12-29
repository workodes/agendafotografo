using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class AssinaturaMap : BaseMap<Assinatura>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Assinatura> builder)
    {
        builder.ToTable("ASSINATURAS");

        builder.Property(x => x.ASN_ASSINANTE_ID).IsRequired();
        builder.Property(x => x.ASN_PLANO_ID).IsRequired();
        builder.Property(x => x.ASN_VALOR).IsRequired().HasColumnType("decimal(12,2)");
        builder.Property(x => x.ASN_PRIMEIRA_COBRANCA).IsRequired().HasColumnType("date");
        builder.Property(x => x.ASN_STATUS).IsRequired().HasConversion<int>();
        builder.Property(x => x.ASN_AMBIENTE).IsRequired();
        builder.Property(x => x.ASN_CLIENTE).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ASN_CHECKOUT).IsRequired().HasMaxLength(50);
        builder.Property(x => x.ASN_CHECKOUT_LINK).HasMaxLength(500);
        builder.Property(x => x.ASN_CHECKOUT_VALIDADE).IsRequired().HasColumnType("datetime");
        builder.Property(x => x.ASN_CODIGO).HasMaxLength(50);
        builder.Property(x => x.ASN_PAGO_ATE).HasColumnType("date");
        builder.Property(x => x.ASN_ESTORNADA).IsRequired();
        builder.Property(x => x.ASN_CONFERIDA_EM).HasColumnType("datetime");
        builder.Property(x => x.ASN_PROXIMA_CONFERENCIA).HasColumnType("datetime");
        builder.Property(x => x.ASN_PENDENCIA).HasConversion<int>();

        builder.HasOne(x => x.Assinante)
            .WithMany()
            .HasForeignKey(x => x.ASN_ASSINANTE_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Plano)
            .WithMany()
            .HasForeignKey(x => x.ASN_PLANO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ASN_ASSINANTE_ID, x.ASN_AMBIENTE, x.ASN_STATUS });
        builder.HasIndex(x => x.ASN_PLANO_ID);
        // Conferência diária (plano 34)
        builder.HasIndex(x => new { x.ASN_STATUS, x.ASN_PROXIMA_CONFERENCIA });
        // Um Checkout e uma assinatura do Asaas pertencem a uma linha só, em cada ambiente (o MySQL aceita vários nulos em ASN_CODIGO)
        builder.HasIndex(x => new { x.ASN_AMBIENTE, x.ASN_CHECKOUT }).IsUnique();
        builder.HasIndex(x => new { x.ASN_AMBIENTE, x.ASN_CODIGO }).IsUnique();
    }
}
