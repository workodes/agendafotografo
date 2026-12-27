using AgendaFotografo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AgendaFotografo.Infra.Data.Mapping;

public class AssinanteMap : BaseMap<Assinante>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Assinante> builder)
    {
        builder.ToTable("ASSINANTES");

        builder.Property(x => x.ASS_NOME).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ASS_CPF_CNPJ).HasMaxLength(18);
        builder.Property(x => x.ASS_EMAIL).IsRequired().HasMaxLength(200);
        builder.Property(x => x.ASS_TELEFONE).HasMaxLength(20);
        builder.Property(x => x.ASS_ATIVO).IsRequired();
        builder.Property(x => x.ASS_TESTE_ATE).HasColumnType("date");
        builder.Property(x => x.ASS_TESTE_USADO).IsRequired();
        builder.Property(x => x.ASS_ULTIMO_AVISO).HasMaxLength(40);
        builder.Property(x => x.ASS_ORIGEM).IsRequired();
        builder.Property(x => x.ASS_TIPO).IsRequired();
        builder.Property(x => x.ASS_ASAAS_CLIENTE).HasMaxLength(50);

        // Plano da conta (plano 24): nulo = Gratuito (ou coordenador antes do Seed)
        builder.HasOne(x => x.Plano)
            .WithMany()
            .HasForeignKey(x => x.ASS_PLANO_ID)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.ASS_NOME);
        builder.HasIndex(x => x.ASS_PLANO_ID);
        // Plano 32: um cliente do Asaas pertence a uma conta só, em cada ambiente (o MySQL aceita vários nulos)
        builder.HasIndex(x => new { x.ASS_ASAAS_AMBIENTE, x.ASS_ASAAS_CLIENTE }).IsUnique();
    }
}
