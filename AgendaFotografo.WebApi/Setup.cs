using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using AgendaFotografo.CrossCutting.Services.Arquivos;
using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.CrossCutting.Services.Google;
using AgendaFotografo.CrossCutting.Services.IA;
using AgendaFotografo.CrossCutting.Services.Mail;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.Infra.Data.Interceptors;
using AgendaFotografo.Infra.Data.Repository;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.Candidaturas;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Services.Avisos;
using AgendaFotografo.WebApi.Services.Chat;
using AgendaFotografo.WebApi.Services.Atividade;
using AgendaFotografo.WebApi.Services.Dashboard;
using AgendaFotografo.WebApi.Services.Emails;
using AgendaFotografo.WebApi.Services.Eventos;
using AgendaFotografo.WebApi.Services.Financeiro;
using AgendaFotografo.WebApi.Services.LinkPublico;
using AgendaFotografo.WebApi.Services.Locais;
using AgendaFotografo.WebApi.Services.Pendencias;
using AgendaFotografo.WebApi.Services.Planos;
using AgendaFotografo.WebApi.Services.TiposEvento;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

namespace AgendaFotografo.WebApi;

public static class Setup
{
    /// <summary>
    /// Política de rate limit do <c>Assinatura/Assinar</c> e <c>Assinatura/Conferir</c> (planos 32 e 33), que dividem o mesmo contador: 10
    /// requisições por minuto por conta (usuário autenticado,
    /// nunca o IP). Exige o <c>UseRateLimiter</c> depois da autenticação e da autorização.
    /// </summary>
    public const string PoliticaAssinatura = "Assinatura";

    public static RateLimitPartition<string> LimiteAssinatura(HttpContext contexto) => RateLimitPartition.GetFixedWindowLimiter(
        contexto.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });

    /// <summary>
    /// Único ponto que monta a connection string: connection string do appsettings (que já traz a senha, por convenção da equipe).
    /// <c>Db:Password</c> (User Secrets ou variável <c>Db__Password</c>), se definido, sobrescreve a senha; a variável
    /// <c>ConnectionStrings__DefaultConection</c> completa também sobrescreve o appsettings (precedência padrão do .NET).
    /// </summary>
    public static MySqlConnectionStringBuilder MontarConnectionString(IConfiguration configuration)
    {
        var baseConexao = configuration.GetConnectionString("DefaultConection");
        if (string.IsNullOrWhiteSpace(baseConexao))
            throw new InvalidOperationException(
                "Connection string 'DefaultConection' não configurada. Defina ConnectionStrings:DefaultConection no appsettings.json ou na variável de ambiente ConnectionStrings__DefaultConection.");

        MySqlConnectionStringBuilder builder;
        try
        {
            builder = new MySqlConnectionStringBuilder(baseConexao);
        }
        catch (Exception)
        {
            // Não repassa a exceção original: ela poderia conter trechos da connection string.
            throw new InvalidOperationException("A connection string 'DefaultConection' está em formato inválido.");
        }

        var senha = configuration["Db:Password"];
        if (!string.IsNullOrEmpty(senha))
            builder.Password = senha;

        if (string.IsNullOrEmpty(builder.Password))
            throw new InvalidOperationException(
                "Senha do banco de dados não configurada. Informe 'Password=' na connection string 'DefaultConection' do appsettings.json " +
                "ou sobrescreva por User Secrets (Db:Password) / variável de ambiente Db__Password.");

        return builder;
    }

    /// <summary>Lê a chave do JWT e exige no mínimo 32 caracteres. Usada pela autenticação e pelo AuthController.</summary>
    public static string ObterJwtKey(IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Key não configurada ou com menos de 32 caracteres. Defina Jwt:Key no appsettings.json ou sobrescreva por User Secrets / " +
                "variável de ambiente Jwt__Key (gere uma com: openssl rand -hex 32).");
        return key;
    }

    public static IServiceCollection AddCustomDbContext(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = MontarConnectionString(configuration).ConnectionString;
        // A detecção abre uma conexão própria com o banco: uma vez por processo, não a cada requisição. Se falhar, a próxima tenta de novo.
        var versaoServidor = new Lazy<ServerVersion>(() => ServerVersion.AutoDetect(connectionString), LazyThreadSafetyMode.PublicationOnly);

        services.AddDbContext<EfDbContext>((sp, options) =>
        {
            options.UseMySql(connectionString, versaoServidor.Value,
                    b => b.MigrationsAssembly(typeof(EfDbContext).Assembly.FullName))
                .AddInterceptors(sp.GetRequiredService<AuditableEntitiesInterceptor>());
        });

        return services;
    }

    public static IServiceCollection AddCustomIdentity(this IServiceCollection services)
    {
        services.AddIdentity<Usuario, IdentityRole>(options =>
        {
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredUniqueChars = 1;
            options.User.RequireUniqueEmail = true;

            // 5 senhas erradas bloqueiam o login por 15 minutos (usuários novos já nascem com lockout habilitado)
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            options.Lockout.AllowedForNewUsers = true;
        })
        .AddEntityFrameworkStores<EfDbContext>()
        .AddDefaultTokenProviders();

        return services;
    }

    public static IServiceCollection AddCustomAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var key = ObterJwtKey(configuration);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                ClockSkew = TimeSpan.Zero
            };

            // Revalida Ativo e role no banco (cache de ~30 s por usuário): usuário inativado, removido ou com perfil alterado
            // perde a sessão (401) sem esperar o token expirar. Assinante sem vínculo ou com o assinante inativo também perde.
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async contexto =>
                {
                    var usuarioId = contexto.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var roleDoToken = contexto.Principal?.FindFirstValue(ClaimTypes.Role);
                    if (string.IsNullOrEmpty(usuarioId))
                    {
                        contexto.Fail("Sessão inválida.");
                        return;
                    }

                    var servicos = contexto.HttpContext.RequestServices;
                    var db = servicos.GetRequiredService<EfDbContext>();
                    var sessao = await servicos.GetRequiredService<SessaoUsuarioCache>()
                        .ObterAsync(db, usuarioId, contexto.HttpContext.RequestAborted);

                    if (!sessao.Existe || !sessao.Ativo || string.IsNullOrEmpty(roleDoToken) || !sessao.Roles.Contains(roleDoToken))
                    {
                        contexto.Fail("Sessão não é mais válida.");
                        return;
                    }

                    // Perfil com conta (Assinante ou Fotografo) sem vínculo ou com o assinante inativo perde a sessão (401)
                    if (RoleNames.ComConta.Contains(roleDoToken) && (sessao.AssinanteId is null || !sessao.AssinanteAtivo))
                        contexto.Fail("Sessão não é mais válida.");
                }
            };
        });

        return services;
    }

    public static IServiceCollection RegisterCustomServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<AuditableEntitiesInterceptor>();
        services.AddMemoryCache();
        services.AddSingleton<SessaoUsuarioCache>();
        services.AddSingleton<PlanoModulosCache>();
        // Acesso por pagamento (plano 35): decisão num ponto só, com cache de 30 s por conta
        services.AddSingleton<AcessoContaCache>();
        services.AddScoped<AcessoConta>();
        services.AddSingleton<VitrineCache>();
        services.AddSingleton<LinkPublicoSegredos>();
        services.AddSingleton<LinkPublicoTentativas>();
        services.AddScoped(typeof(IBaseRepository<>), typeof(BaseRepository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<AssinanteEscopo>();
        services.AddScoped<ModulosAcesso>();
        services.AddScoped<VitrineConsulta>();
        services.AddScoped<FotografoEscopo>();
        services.AddScoped<AgendaFotografo.WebApi.Services.Escalas.EscalaFotografoConsultas>();
        services.AddScoped<IAssinanteInicializacao, AssinanteInicializacao>();
        services.AddScoped<AssinanteCadastro>();
        services.AddScoped<AssinantePlanoTroca>();
        services.AddScoped<TipoEventoPadrao>();
        services.AddScoped<EscalaConsultas>();
        services.AddScoped<VagaConsultas>();
        services.AddScoped<PendenciaConsultas>();
        services.AddScoped<AgendaConsulta>();
        services.AddScoped<AvisoConsultas>();
        services.AddScoped<DashboardConsultas>();
        services.AddScoped<AtividadeConsultas>();
        services.AddScoped<FinanceiroConsultas>();
        services.AddScoped<GastoFixoGeracao>();
        services.AddScoped<PendenciaChecklistPadrao>();

        // Assistente com IA (OpenAI ou Azure OpenAI): IA:Provedor, ApiKey, Modelo (e Endpoint no Azure); configuração incompleta desliga o chat (sem quebrar a subida)
        services.AddIAChat(configuration);
        services.AddSingleton<ChatLimiteDiario>();
        services.AddScoped<ChatFerramentas>();
        services.AddHostedService<ChatAvisoInicial>();

        // Autocomplete de locais (Geoapify): chave em Geoapify:ApiKey, nunca no SPA
        services.AddHttpClient<LocalBusca>(c => c.Timeout = TimeSpan.FromSeconds(5));
        services.AddHttpClient<LinkMapsExpansor>(c => c.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        // Pagamento pelo Asaas (plano 31): Asaas:ApiKey vazia = desligado. A chave só vai aos endereços oficiais, sem seguir redirecionamento
        // e os logs do HttpClient ficam desligados: o endereço traz códigos do Asaas (o AsaasClient já registra as falhas sem eles).
        services.AddSingleton(AsaasSettings.Ler(configuration));
        services.AddHttpClient<AsaasClient>(c => c.Timeout = AsaasClient.TempoLimite)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddHostedService<AsaasAvisoInicial>();
        // Cliente no Asaas (plano 32): trava por conta em memória (uma só instância da API)
        services.AddSingleton<AsaasTravas>();
        services.AddScoped<AsaasClientes>();
        // Assinatura pelo Checkout do Asaas (plano 33); usa a mesma trava por conta
        services.AddScoped<Assinaturas>();
        // Avisos do Asaas (plano 34): sinal que acorda o processamento em segundo plano
        services.AddSingleton<AsaasEventosSinal>();
        // Rotina em segundo plano: avisos e conferência diária (ver CLAUDE.md, "Publicação (IIS)")
        services.AddHostedService<AsaasEventosProcessador>();

        // Login/cadastro com Google: Google:ClientId (vazio = Google desligado). Validação do ID token só na API.
        services.AddSingleton(new GoogleSettings { ClientId = (configuration["Google:ClientId"] ?? string.Empty).Trim() });
        services.AddSingleton<IGoogleTokenValidador, GoogleTokenValidador>();

        // E-mails de conta (plano 18). Modo decidido na subida: Smtp (configuração completa), Pasta (só Development, configuração incompleta e
        // MailSettings:GravarEmPasta diferente de false) ou Desligado (todo o resto, inclusive Production sem configuração).
        services.Configure<MailSettings>(configuration.GetSection("MailSettings"));
        services.AddSingleton<IEmailService>(sp =>
        {
            var ambiente = sp.GetRequiredService<IHostEnvironment>();
            var configuracao = sp.GetRequiredService<IOptions<MailSettings>>();
            var modo = DecidirModoEmail(configuracao.Value, ambiente);
            var pasta = Path.Combine(ambiente.ContentRootPath, "App_Data", "emails");
            return new EmailService(configuracao, modo, pasta, sp.GetRequiredService<ILogger<EmailService>>());
        });
        services.AddSingleton<FilaEmail>();
        services.AddHostedService<EnvioEmailEmSegundoPlano>();
        services.AddSingleton<FilaPedidoNovaSenha>();
        services.AddHostedService<ProcessadorPedidoNovaSenha>();
        services.AddHostedService<EmailAvisoInicial>();
        services.AddSingleton<EmailModelos>();
        services.AddScoped<CodigoEmail>();
        services.AddScoped<EmailsConta>();
        // E-mails de acesso (plano 35), enviados pela rotina AsaasEventosProcessador
        services.AddSingleton<RodizioEmailsAcesso>();
        services.AddScoped<EmailsAcesso>();

        // Arquivos do evento: disco, fora do wwwroot (Arquivos:Pasta vazio = <ContentRoot>/App_Data/arquivos)
        services.AddSingleton(new ArquivoSettings { Pasta = configuration["Arquivos:Pasta"] ?? string.Empty });
        services.AddSingleton<IArquivoStorage>(sp => new ArquivoStorageDisco(
            sp.GetRequiredService<ArquivoSettings>(),
            sp.GetRequiredService<IHostEnvironment>().ContentRootPath));

        services.AddScoped<Seed>();
        return services;
    }

    /// <summary>Smtp quando a configuração está completa; Pasta só no Development (e sem GravarEmPasta=false); Desligado no resto.</summary>
    internal static ModoEmail DecidirModoEmail(MailSettings configuracao, IHostEnvironment ambiente)
    {
        if (EmailService.Verificar(configuracao) is null) return ModoEmail.Smtp;
        return ambiente.IsDevelopment() && configuracao.GravarEmPasta ? ModoEmail.Pasta : ModoEmail.Desligado;
    }

    public static async Task RegisterCustomSeedAsync(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var seed = scope.ServiceProvider.GetRequiredService<Seed>();
        await seed.ExecuteAsync();
    }
}

public static class MigrationManager
{
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EfDbContext>();
        await context.Database.MigrateAsync();
    }
}
