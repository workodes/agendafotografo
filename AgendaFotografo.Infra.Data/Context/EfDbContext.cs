using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Infra.Data.Mapping;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.Infra.Data.Context;

public class EfDbContext(DbContextOptions<EfDbContext> options) : IdentityDbContext<Usuario>(options)
{
    public DbSet<AsaasEvento> AsaasEventos => Set<AsaasEvento>();
    public DbSet<Assinante> Assinantes => Set<Assinante>();
    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();
    public DbSet<GastoFixo> GastosFixos => Set<GastoFixo>();
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<Evento> Eventos => Set<Evento>();
    public DbSet<EventoArquivo> EventoArquivos => Set<EventoArquivo>();
    public DbSet<EventoCandidatura> EventoCandidaturas => Set<EventoCandidatura>();
    public DbSet<EventoGrupo> EventoGrupos => Set<EventoGrupo>();
    public DbSet<EventoLink> EventoLinks => Set<EventoLink>();
    public DbSet<EventoMembro> EventoMembros => Set<EventoMembro>();
    public DbSet<EventoPessoal> EventosPessoais => Set<EventoPessoal>();
    public DbSet<EventoPendencia> EventoPendencias => Set<EventoPendencia>();
    public DbSet<Grupo> Grupos => Set<Grupo>();
    public DbSet<GrupoMembro> GrupoMembros => Set<GrupoMembro>();
    public DbSet<Membro> Membros => Set<Membro>();
    public DbSet<PendenciaModelo> PendenciaModelos => Set<PendenciaModelo>();
    public DbSet<Organizador> Organizadores => Set<Organizador>();
    public DbSet<Plano> Planos => Set<Plano>();
    public DbSet<PlanoModulo> PlanoModulos => Set<PlanoModulo>();
    public DbSet<TipoEvento> TiposEvento => Set<TipoEvento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Tabelas do Identity em maiúsculas, como as demais tabelas do projeto
        modelBuilder.Entity<Usuario>().ToTable("ASPNETUSERS");
        modelBuilder.Entity<IdentityRole>().ToTable("ASPNETROLES");
        modelBuilder.Entity<IdentityRoleClaim<string>>().ToTable("ASPNETROLECLAIMS");
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("ASPNETUSERCLAIMS");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("ASPNETUSERLOGINS");
        modelBuilder.Entity<IdentityUserRole<string>>().ToTable("ASPNETUSERROLES");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("ASPNETUSERTOKENS");

        // Vínculo do usuário com perfil Assinante (FK opcional, Restrict, índice)
        modelBuilder.Entity<Usuario>(b =>
        {
            b.HasOne(x => x.Assinante)
                .WithMany()
                .HasForeignKey(x => x.AssinanteId)
                .OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.AssinanteId);
        });

        modelBuilder.ApplyConfiguration(new AsaasEventoMap());
        modelBuilder.ApplyConfiguration(new AssinanteMap());
        modelBuilder.ApplyConfiguration(new AssinaturaMap());
        modelBuilder.ApplyConfiguration(new EventoMap());
        modelBuilder.ApplyConfiguration(new EventoArquivoMap());
        modelBuilder.ApplyConfiguration(new EventoCandidaturaMap());
        modelBuilder.ApplyConfiguration(new EventoGrupoMap());
        modelBuilder.ApplyConfiguration(new EventoLinkMap());
        modelBuilder.ApplyConfiguration(new EventoMembroMap());
        modelBuilder.ApplyConfiguration(new EventoPendenciaMap());
        modelBuilder.ApplyConfiguration(new EventoPessoalMap());
        modelBuilder.ApplyConfiguration(new GastoFixoMap());
        modelBuilder.ApplyConfiguration(new GrupoMap());
        modelBuilder.ApplyConfiguration(new GrupoMembroMap());
        modelBuilder.ApplyConfiguration(new LancamentoMap());
        modelBuilder.ApplyConfiguration(new MembroMap());
        modelBuilder.ApplyConfiguration(new OrganizadorMap());
        modelBuilder.ApplyConfiguration(new PendenciaModeloMap());
        modelBuilder.ApplyConfiguration(new PlanoMap());
        modelBuilder.ApplyConfiguration(new PlanoModuloMap());
        modelBuilder.ApplyConfiguration(new TipoEventoMap());
    }
}
