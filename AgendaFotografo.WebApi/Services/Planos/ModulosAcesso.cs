using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Security;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Planos;

/// <summary>
/// Plano e módulos liberados de uma conta. <c>AssinanteId</c> só para log (nunca vai ao JSON). <c>Tipo</c> (plano 30) é o tipo do plano da
/// conta; sem plano ou <c>PLA_TIPO = 0</c> vale Organizador. Os <c>Modulos</c> de um plano Individual nunca trazem os de
/// <see cref="ModulosCatalogo.SoOrganizador"/>.
/// </summary>
public sealed record ModulosUsuario(Guid? AssinanteId, string? PlanoNome, IReadOnlySet<ModuloPlano> Modulos, TipoPlano Tipo = TipoPlano.Organizador)
{
    public static readonly ModulosUsuario Vazio = new(null, null, new HashSet<ModuloPlano>());
}

/// <summary>
/// Ponto ÚNICO que decide os módulos liberados (plano 24). Tudo vem do banco: <c>Usuario -&gt; Assinante.ASS_PLANO_ID</c> (pelo
/// <see cref="SessaoUsuarioCache"/>, o mesmo da revalidação do JWT) e <c>PLANOMODULOS</c> (pelo <see cref="PlanoModulosCache"/>), os dois com
/// 30 s e invalidados por <c>Assinante/AlterarPlano</c>, <c>Plano/Atualizar</c> e <c>Plano/Excluir</c>. Nunca de claim, body ou query.
/// Plano 30: plano do tipo Individual nunca tem os módulos de <see cref="ModulosCatalogo.SoOrganizador"/>, em nenhum método.
/// Fora da role Assinante = conjunto vazio (o Admin e o Gratuito não passam pelo filtro de módulos). Assinante sem plano = só a base.
/// </summary>
public class ModulosAcesso(ICurrentUser currentUser, EfDbContext db, SessaoUsuarioCache sessaoCache, PlanoModulosCache planoModulosCache)
{
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly EfDbContext _db = db;
    private readonly SessaoUsuarioCache _sessaoCache = sessaoCache;
    private readonly PlanoModulosCache _planoModulosCache = planoModulosCache;

    private ModulosUsuario? _doUsuarioLogado;

    /// <summary>Módulos do usuário logado (memorizados na requisição).</summary>
    public async Task<ModulosUsuario> ObterAsync(CancellationToken cancellationToken)
        => _doUsuarioLogado ??= await ObterParaUsuarioAsync(_currentUser.UserIdentity.Id, _currentUser.UserIdentity.Role, cancellationToken);

    /// <summary>Módulos de um usuário pelo Id e pela role (usado no login, quando ainda não há usuário no contexto).</summary>
    public async Task<ModulosUsuario> ObterParaUsuarioAsync(string usuarioId, string role, CancellationToken cancellationToken)
    {
        if (role != RoleNames.Assinante || string.IsNullOrEmpty(usuarioId)) return ModulosUsuario.Vazio;

        var sessao = await _sessaoCache.ObterAsync(_db, usuarioId, cancellationToken);
        if (sessao.AssinanteId is null) return ModulosUsuario.Vazio;
        return await DoPlanoAsync(sessao.AssinanteId, sessao.PlanoId, cancellationToken);
    }

    /// <summary>O módulo está liberado para o usuário logado?</summary>
    public async Task<bool> LiberadoAsync(ModuloPlano modulo, CancellationToken cancellationToken)
        => (await ObterAsync(cancellationToken)).Modulos.Contains(modulo);

    /// <summary>
    /// O módulo está liberado para a conta informada? Usado sem usuário logado (link público) e por serviços que recebem o assinante
    /// em vez do usuário logado. Só conta com plano (ASS_TIPO = 1) tem módulos; Gratuito ou inexistente = não.
    /// </summary>
    public async Task<bool> LiberadoParaAssinanteAsync(Guid assinanteId, ModuloPlano modulo, CancellationToken cancellationToken)
    {
        var conta = await _db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => new { a.ASS_TIPO, a.ASS_PLANO_ID })
            .FirstOrDefaultAsync(cancellationToken);
        if (conta is null || conta.ASS_TIPO != TipoAssinante.Coordenador) return false;
        return (await DoPlanoAsync(assinanteId, conta.ASS_PLANO_ID, cancellationToken)).Modulos.Contains(modulo);
    }

    /// <summary>
    /// Ids dos assinantes (conta com plano, ASS_TIPO = 1) cujo plano libera o módulo, como consulta (para usar dentro de outra consulta, sem N+1).
    /// Tudo do banco, sem cache; mesma regra de <see cref="LiberadoParaAssinanteAsync"/>.
    /// </summary>
    public IQueryable<Guid> AssinantesComModulo(ModuloPlano modulo)
    {
        var consulta = _db.Assinantes.AsNoTracking()
            .Where(a => a.ASS_TIPO == TipoAssinante.Coordenador && a.ASS_PLANO_ID != null
                        && _db.PlanoModulos.Any(m => m.PLM_PLANO_ID == a.ASS_PLANO_ID && m.PLM_MODULO == modulo));

        // Plano 30: módulo só de Organizador exige plano que não seja Individual (PLA_TIPO = 0 vale Organizador)
        if (ModulosCatalogo.SoOrganizador.Contains(modulo))
            consulta = consulta.Where(a => _db.Planos.Any(p => p.Id == a.ASS_PLANO_ID && p.PLA_TIPO != TipoPlano.Individual));

        return consulta.Select(a => a.Id);
    }

    /// <summary>
    /// Tipo do plano da conta informada (plano 30), do banco. Sem plano, conta inexistente ou plano sem tipo (<c>PLA_TIPO = 0</c>) = Organizador.
    /// Usado por quem precisa decidir por tipo sem usuário logado (ex.: avisos e Assistente, etapa 2).
    /// </summary>
    public async Task<TipoPlano> TipoDoPlanoParaAssinanteAsync(Guid assinanteId, CancellationToken cancellationToken)
    {
        var planoId = await _db.Assinantes.AsNoTracking().Where(a => a.Id == assinanteId)
            .Select(a => a.ASS_PLANO_ID).FirstOrDefaultAsync(cancellationToken);
        if (planoId is null) return TipoPlano.Organizador;

        var info = await ObterInfoDoPlanoAsync(planoId.Value, cancellationToken);
        return info?.Tipo ?? TipoPlano.Organizador;
    }

    /// <summary>
    /// Módulos marcados no plano Gratuito, para o menu com cadeado do SPA (plano 27). Só responde para a role <c>Fotografo</c> cuja conta está
    /// no plano <see cref="PlanosPadrao.GratuitoId"/> (plano e conta do banco, pelo <see cref="SessaoUsuarioCache"/>; nunca de claim, body ou
    /// query); qualquer outra role ou plano = vazio. Método à parte: <b>não libera nada</b>. <see cref="ObterAsync"/>, <see cref="LiberadoAsync"/>
    /// e os demais seguem decidindo o acesso, e o Gratuito continua fora do filtro de módulos.
    /// </summary>
    public async Task<ModulosUsuario> ObterCadeadosAsync(CancellationToken cancellationToken)
    {
        var usuarioId = _currentUser.UserIdentity.Id;
        if (_currentUser.UserIdentity.Role != RoleNames.Fotografo || string.IsNullOrEmpty(usuarioId)) return ModulosUsuario.Vazio;

        var sessao = await _sessaoCache.ObterAsync(_db, usuarioId, cancellationToken);
        if (sessao.AssinanteId is null || sessao.PlanoId != PlanosPadrao.GratuitoId) return ModulosUsuario.Vazio;
        return await DoPlanoAsync(sessao.AssinanteId, sessao.PlanoId, cancellationToken);
    }

    private async Task<PlanoModulosInfo?> ObterInfoDoPlanoAsync(Guid planoId, CancellationToken cancellationToken)
        => await _planoModulosCache.ObterAsync(planoId, async () =>
        {
            var plano = await _db.Planos.AsNoTracking().Where(p => p.Id == planoId).Select(p => new { p.PLA_NOME, p.PLA_TIPO })
                .FirstOrDefaultAsync(cancellationToken);
            if (plano is null) return null;

            var modulos = await _db.PlanoModulos.AsNoTracking().Where(m => m.PLM_PLANO_ID == planoId)
                .Select(m => m.PLM_MODULO).ToListAsync(cancellationToken);
            // Só valores do enum (um número antigo que saiu do código não libera nada); PLA_TIPO = 0 (sem tipo) vale Organizador
            var tipo = plano.PLA_TIPO == TipoPlano.Individual ? TipoPlano.Individual : TipoPlano.Organizador;
            return new PlanoModulosInfo(plano.PLA_NOME, modulos.Where(Enum.IsDefined).ToHashSet(), tipo);
        });

    private async Task<ModulosUsuario> DoPlanoAsync(Guid? assinanteId, Guid? planoId, CancellationToken cancellationToken)
    {
        if (planoId is null) return ModulosUsuario.Vazio with { AssinanteId = assinanteId };

        var info = await ObterInfoDoPlanoAsync(planoId.Value, cancellationToken);
        if (info is null) return ModulosUsuario.Vazio with { AssinanteId = assinanteId };

        // Plano 30: o Individual nunca tem os módulos só de Organizador, mesmo com linha em PLANOMODULOS
        IReadOnlySet<ModuloPlano> modulos = info.Tipo == TipoPlano.Individual
            ? info.Modulos.Where(m => !ModulosCatalogo.SoOrganizador.Contains(m)).ToHashSet()
            : info.Modulos;
        return new ModulosUsuario(assinanteId, info.Nome, modulos, info.Tipo);
    }
}
