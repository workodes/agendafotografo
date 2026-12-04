using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Services.TiposEvento;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Services.Assinantes;

/// <summary>
/// Passa uma conta para um plano com conta de coordenador (<c>ASS_TIPO = 1</c>), ponto único desse trecho (plano 27): usado pelo
/// <c>AssinanteController.AlterarPlano</c> (Admin) e pelo <c>UpgradePlanoController.Trocar</c> (a própria conta Gratuito). Também é o ponto único
/// da invariante <c>ASS_TIPO = 2</c> se e somente se <c>ASS_PLANO_ID = GratuitoId</c> para este sentido da troca.
/// Roda DENTRO da transação de quem chama: só altera entidades rastreadas e inclui no contexto; <b>nunca</b> salva, faz commit nem invalida
/// a sessão (quem chama faz o <c>SaveChanges</c>, o commit e, só depois, o <c>SessaoUsuarioCache.Invalidar</c>). Não mexe em <c>ASS_TESTE_ATE</c>.
/// </summary>
public class AssinantePlanoTroca(UserManager<Usuario> userManager, EfDbContext db, TipoEventoPadrao tipoEventoPadrao)
{
    private readonly UserManager<Usuario> _userManager = userManager;
    private readonly EfDbContext _db = db;
    private readonly TipoEventoPadrao _tipoEventoPadrao = tipoEventoPadrao;

    /// <summary>
    /// Grava <c>ASS_TIPO = Coordenador</c> e <c>ASS_PLANO_ID</c>, troca a role Fotografo por Assinante em cada usuário (que devem estar rastreados
    /// no mesmo <see cref="EfDbContext"/>) e cria os tipos de evento padrão se a conta não tiver nenhum (ativo ou não). O plano não pode ser o
    /// Gratuito (erro de programação, <see cref="InvalidOperationException"/>).
    /// </summary>
    public async Task PassarParaPlanoComContaAsync(Assinante assinante, IEnumerable<Usuario> usuarios, Plano plano,
        CancellationToken cancellationToken)
    {
        if (plano.Id == PlanosPadrao.GratuitoId)
            throw new InvalidOperationException("O plano Gratuito não é um plano com conta de coordenador.");

        assinante.ASS_TIPO = TipoAssinante.Coordenador;
        assinante.ASS_PLANO_ID = plano.Id;

        foreach (var usuario in usuarios)
            await TrocarRoleAsync(usuario, RoleNames.Fotografo, RoleNames.Assinante);

        // Conta com plano cria eventos: precisa dos tipos de evento padrão (só se não tiver nenhum, ativo ou não)
        if (!await _db.TiposEvento.AnyAsync(t => t.TPE_ASSINANTE_ID == assinante.Id, cancellationToken))
            await _tipoEventoPadrao.CriarPadroesAsync(assinante.Id, cancellationToken);
    }

    /// <summary>Tira a role antiga (se tiver) e dá a nova (se ainda não tiver). Falha do Identity = exceção (a transação é desfeita).</summary>
    public async Task TrocarRoleAsync(Usuario usuario, string roleAntiga, string roleNova)
    {
        if (await _userManager.IsInRoleAsync(usuario, roleAntiga))
        {
            var removeu = await _userManager.RemoveFromRoleAsync(usuario, roleAntiga);
            if (!removeu.Succeeded) throw new Exception("Não foi possível alterar o perfil do usuário de acesso.");
        }
        if (!await _userManager.IsInRoleAsync(usuario, roleNova))
        {
            var deu = await _userManager.AddToRoleAsync(usuario, roleNova);
            if (!deu.Succeeded) throw new Exception("Não foi possível alterar o perfil do usuário de acesso.");
        }
    }
}
