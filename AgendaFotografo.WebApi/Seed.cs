using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.TiposEvento;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi;

public class Seed(RoleManager<IdentityRole> roleManager, UserManager<Usuario> userManager, EfDbContext db,
    TipoEventoPadrao tipoEventoPadrao, IConfiguration configuration, IHostEnvironment environment, ILogger<Seed> logger)
{
    public const string AdminEmail = "admin@agendafotografo.com.br";
    public const string AdminNome = "Administrador";

    // Senha padrão do admin inicial (decisão do colaborador: fica no código e vai para o git).
    // Seed:AdminPassword, se preenchido, tem prioridade. Só vale na criação: admin existente não é alterado.
    public const string SenhaPadraoAdmin = "Af94d18aa6170fd9a58f617";

    public async Task ExecuteAsync()
    {
        foreach (var role in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        await GarantirAdminAsync();

        // Roda sempre: planos padrão, plano das contas sem plano e contas Gratuito no plano Gratuito (planos 24 e 26)
        await GarantirPlanosPadraoAsync();

        // Roda sempre, depois do admin
        await GarantirTiposEventoPadraoAsync();

        // Roda sempre, ANTES de zerar o teste dos fotógrafos: quem tem data de teste já teve teste (plano 35)
        await MarcarTesteUsadoAsync();

        // Roda sempre: fotógrafo não tem teste grátis (plano 21)
        await ZerarTesteDosFotografosAsync();
    }

    private async Task GarantirAdminAsync()
    {
        var email = AdminEmail;
        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            var emDesenvolvimento = environment.IsDevelopment();
            var senha = configuration["Seed:AdminPassword"];
            if (string.IsNullOrEmpty(senha))
                senha = SenhaPadraoAdmin;

            admin = new Usuario
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                LockoutEnabled = true,
                FullName = AdminNome,
                CreatedAt = DateTime.Now,
                Ativo = true,
                // Admin criado fora do Development nasce com troca de senha obrigatória.
                ExigirTrocaSenha = !emDesenvolvimento
            };

            var result = await userManager.CreateAsync(admin, senha);
            if (!result.Succeeded)
                throw new Exception("Falha ao criar o usuário admin inicial: " + string.Join("; ", result.Errors.Select(e => e.Description)));

            logger.LogInformation("Usuário admin inicial criado (ambiente {Ambiente}).", environment.EnvironmentName);
        }

        // O bloqueio por tentativas só vale com o lockout habilitado (admin criado antes dessa regra pode estar sem)
        if (!admin.LockoutEnabled)
            await userManager.SetLockoutEnabledAsync(admin, true);

        if (!await userManager.IsInRoleAsync(admin, RoleNames.Admin))
            await userManager.AddToRoleAsync(admin, RoleNames.Admin);
    }

    /// <summary>
    /// Idempotente (planos 24 e 26): cria, pelo Id fixo e só se não existirem, os planos "Gratuito" (ordem 1, sem módulos), "Fotógrafo pago"
    /// (ordem 2, sem módulos: plano 30, a Visão da semana é só do plano Organizador) e "Organizador completo" (ordem 3, todos os módulos do enum: 1, 2, 4, 5, 6 e 7; o 3 é reservado; destaque),
    /// todos com R$ 0,00 (decisão D8 do plano 26: o Admin ajusta os valores pela tela antes de publicar), Mensal, ativos e na vitrine. Plano
    /// que já existe não é renomeado, reordenado nem tem os módulos alterados (o Admin manda; módulo novo não é ligado sozinho). Depois:
    /// toda conta com plano (ASS_TIPO = 1) sem plano recebe o "Organizador completo"; toda conta Gratuito (ASS_TIPO = 2) fora do plano
    /// Gratuito passa para ele (invariante do plano 26); e o plano do autocadastro volta para a vitrine se estiver fora dela. Um único
    /// SaveChanges; o log traz só quantidades. Plano 27: os planos nascem tipados (Gratuito e Fotógrafo pago = Individual, Organizador
    /// completo = Organizador) e plano com PLA_TIPO = 0 recebe o tipo (só o Gratuito já tipado é corrigido, para Individual).
    /// </summary>
    private async Task GarantirPlanosPadraoAsync()
    {
        var idsPadrao = new[] { PlanosPadrao.GratuitoId, PlanosPadrao.FotografoId, PlanosPadrao.CoordenadorCompletoId };
        var existentes = await db.Planos.AsNoTracking().Where(p => idsPadrao.Contains(p.Id)).Select(p => p.Id).ToListAsync();

        var planosCriados = 0;
        if (!existentes.Contains(PlanosPadrao.GratuitoId))
        {
            AdicionarPlano(PlanosPadrao.GratuitoId, PlanosPadrao.GratuitoNome, TipoPlano.Individual, 1, false, []);
            planosCriados++;
        }
        if (!existentes.Contains(PlanosPadrao.FotografoId))
        {
            AdicionarPlano(PlanosPadrao.FotografoId, PlanosPadrao.FotografoNome, TipoPlano.Individual, 2, false, []);
            planosCriados++;
        }
        if (!existentes.Contains(PlanosPadrao.CoordenadorCompletoId))
        {
            AdicionarPlano(PlanosPadrao.CoordenadorCompletoId, PlanosPadrao.CoordenadorCompletoNome, TipoPlano.Organizador, 3, true, Enum.GetValues<ModuloPlano>());
            planosCriados++;
        }

        var semPlano = await db.Assinantes
            .Where(a => a.ASS_TIPO == TipoAssinante.Coordenador && a.ASS_PLANO_ID == null)
            .ToListAsync();
        foreach (var assinante in semPlano)
            assinante.ASS_PLANO_ID = PlanosPadrao.CoordenadorCompletoId;

        // Plano 26: a conta Gratuito fica ligada ao plano Gratuito (ASS_TIPO = 2 se e somente se ASS_PLANO_ID = GratuitoId)
        var gratuitosForaDoPlano = await db.Assinantes
            .Where(a => a.ASS_TIPO == TipoAssinante.Fotografo && (a.ASS_PLANO_ID == null || a.ASS_PLANO_ID != PlanosPadrao.GratuitoId))
            .ToListAsync();
        foreach (var assinante in gratuitosForaDoPlano)
            assinante.ASS_PLANO_ID = PlanosPadrao.GratuitoId;

        // Plano 26: o plano do autocadastro sempre aparece na vitrine (o recém-criado acima já nasce nela)
        var autocadastroForaDaVitrine = await db.Planos
            .Where(p => p.Id == PlanosPadrao.CoordenadorCompletoId && !p.PLA_MOSTRAR_LANDING)
            .ToListAsync();
        foreach (var plano in autocadastroForaDaVitrine)
            plano.PLA_MOSTRAR_LANDING = true;

        // Plano 27: planos sem tipo (PLA_TIPO = 0, linhas anteriores à migration PlanoTipo) recebem Individual (Gratuito e Fotógrafo pago,
        // pelo Id) ou Organizador (os demais). Plano já tipado nunca é reescrito; a única exceção é o Gratuito, sempre Individual.
        // Não mexe em módulos de nenhum plano (D6).
        var planosSemTipo = await db.Planos.Where(p => (int)p.PLA_TIPO == 0).ToListAsync();
        foreach (var plano in planosSemTipo)
            plano.PLA_TIPO = plano.Id == PlanosPadrao.GratuitoId || plano.Id == PlanosPadrao.FotografoId
                ? TipoPlano.Individual
                : TipoPlano.Organizador;

        var gratuitoForaDeIndividual = await db.Planos
            .Where(p => p.Id == PlanosPadrao.GratuitoId && (int)p.PLA_TIPO != 0 && p.PLA_TIPO != TipoPlano.Individual)
            .ToListAsync();
        foreach (var plano in gratuitoForaDeIndividual)
            plano.PLA_TIPO = TipoPlano.Individual;

        // Um único SaveChanges: os planos são inseridos antes das contas que apontam para eles (o EF ordena pela FK)
        if (planosCriados > 0 || semPlano.Count > 0 || gratuitosForaDoPlano.Count > 0 || autocadastroForaDaVitrine.Count > 0
            || planosSemTipo.Count > 0 || gratuitoForaDeIndividual.Count > 0)
            await db.SaveChangesAsync();

        logger.LogInformation("Planos padrão criados: {Planos}. Contas com plano colocadas no plano padrão: {Assinantes}. " +
            "Contas Gratuito ligadas ao plano Gratuito: {Gratuitos}. Plano do autocadastro devolvido à vitrine: {Vitrine}. " +
            "Planos tipados: {Tipados}. Gratuito corrigido para Individual: {GratuitoCorrigido}.",
            planosCriados, semPlano.Count, gratuitosForaDoPlano.Count, autocadastroForaDaVitrine.Count,
            planosSemTipo.Count, gratuitoForaDeIndividual.Count);
    }

    private void AdicionarPlano(Guid id, string nome, TipoPlano tipo, int ordem, bool destaque, IEnumerable<ModuloPlano> modulos)
    {
        db.Planos.Add(new Plano
        {
            Id = id,
            PLA_NOME = nome,
            PLA_VALOR = 0m,
            PLA_RECORRENCIA = RecorrenciaPlano.Mensal,
            PLA_TIPO = tipo,
            PLA_ATIVO = true,
            PLA_MOSTRAR_LANDING = true,
            PLA_ORDEM = ordem,
            PLA_DESTAQUE = destaque
        });
        foreach (var modulo in modulos)
            db.PlanoModulos.Add(new PlanoModulo { PLM_PLANO_ID = id, PLM_MODULO = modulo });
    }

    /// <summary>
    /// Idempotente: cada assinante SEM nenhum tipo de evento (ativo ou não) recebe os tipos padrão. Quem já tem algum não é tocado.
    /// </summary>
    private async Task GarantirTiposEventoPadraoAsync()
    {
        var assinantesSemTipos = await db.Assinantes.AsNoTracking()
            .Where(a => a.ASS_TIPO == TipoAssinante.Coordenador && !db.TiposEvento.Any(t => t.TPE_ASSINANTE_ID == a.Id))
            .Select(a => a.Id)
            .ToListAsync();

        foreach (var assinanteId in assinantesSemTipos)
            await tipoEventoPadrao.CriarPadroesAsync(assinanteId, CancellationToken.None);

        // Um único SaveChanges: grava todos os assinantes ou nenhum
        if (assinantesSemTipos.Count > 0)
            await db.SaveChangesAsync();

        logger.LogInformation("Tipos de evento padrão criados para {Quantidade} assinante(s).", assinantesSemTipos.Count);
    }

    /// <summary>
    /// Idempotente (plano 35): marca <c>ASS_TESTE_USADO</c> em quem tem <c>ASS_TESTE_ATE</c> preenchido. Direto no banco, sem mudar o
    /// <c>UpdatedAt</c>. Quem já teve a data apagada (voltou ao Gratuito antes disso) não é identificável. O log traz só a quantidade.
    /// </summary>
    private async Task MarcarTesteUsadoAsync()
    {
        var marcadas = await db.Assinantes
            .Where(a => a.ASS_TESTE_ATE != null && !a.ASS_TESTE_USADO)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ASS_TESTE_USADO, true));

        logger.LogInformation("Teste grátis marcado como usado em {Quantidade} conta(s).", marcadas);
    }

    /// <summary>
    /// Idempotente (plano 21): contas Fotografo não têm teste grátis; zera ASS_TESTE_ATE das que ainda têm prazo. Um único SaveChanges.
    /// O log traz só a quantidade.
    /// </summary>
    private async Task ZerarTesteDosFotografosAsync()
    {
        var fotografos = await db.Assinantes
            .Where(a => a.ASS_TIPO == TipoAssinante.Fotografo && a.ASS_TESTE_ATE != null)
            .ToListAsync();

        foreach (var fotografo in fotografos)
            fotografo.ASS_TESTE_ATE = null;

        if (fotografos.Count > 0)
            await db.SaveChangesAsync();

        logger.LogInformation("Teste grátis zerado para {Quantidade} conta(s) de fotógrafo.", fotografos.Count);
    }
}
