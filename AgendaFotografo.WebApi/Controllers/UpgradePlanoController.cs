using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.UpgradePlano;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Planos;
using AgendaFotografo.WebApi.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TesteGratisRegra = AgendaFotografo.WebApi.Services.Assinantes.TesteGratis;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Upgrade da conta Gratuito (plano 27; só a role Fotografo, Admin e Assinante = 403 pela role). A própria conta troca o Gratuito por um plano
/// Individual pago: <c>GET Planos</c> (lista do modal), <c>GET Modulos</c> (módulos com cadeado no menu) e <c>POST Trocar</c>. Sem
/// <c>[ModuloPlano]</c> (o Fotografo não passa pelo filtro). Toda resposta é <c>no-store</c>. O tenant vem sempre do banco
/// (<see cref="FotografoEscopo"/>), nunca de claim, body ou query. Não envia e-mail e nunca loga documento, e-mail, nome nem telefone.
/// </summary>
[Authorize(Roles = RoleNames.Fotografo)]
public class UpgradePlanoController(
    IUnitOfWork unitOfWork,
    EfDbContext db,
    FotografoEscopo fotografoEscopo,
    VitrineConsulta vitrineConsulta,
    ModulosAcesso modulosAcesso,
    AssinantePlanoTroca planoTroca,
    SessaoUsuarioCache sessaoCache,
    AcessoContaCache acessoCache,
    AcessoConta acessoConta,
    IConfiguration configuration,
    ILogger<UpgradePlanoController> logger) : AgendaFotografoController
{
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly EfDbContext _db = db;
    private readonly FotografoEscopo _fotografoEscopo = fotografoEscopo;
    private readonly VitrineConsulta _vitrineConsulta = vitrineConsulta;
    private readonly ModulosAcesso _modulosAcesso = modulosAcesso;
    private readonly AssinantePlanoTroca _planoTroca = planoTroca;
    private readonly SessaoUsuarioCache _sessaoCache = sessaoCache;
    private readonly AcessoContaCache _acessoCache = acessoCache;
    private readonly AcessoConta _acessoConta = acessoConta;
    private readonly IConfiguration _configuration = configuration;
    private readonly ILogger<UpgradePlanoController> _logger = logger;

    private const string MsgEscolhaPlano = "Escolha o plano.";
    private const string MsgNaoEstaNoGratuito = "Sua conta não está no plano Gratuito.";
    private const string MsgPlanoIndisponivel = "Este plano não está disponível. Escolha outro plano.";
    private const string MsgSemUsuario = "Assinante sem usuário de acesso.";

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        base.OnActionExecuting(context);
    }

    private IActionResult SemVinculo() => StatusCode(StatusCodes.Status403Forbidden, AssinanteEscopo.MensagemSemVinculo);

    /// <summary>
    /// Planos do modal de upgrade: ativos, na landing, Individuais e que não sejam o Gratuito (mesma lista e cache da vitrine). Só para exibir:
    /// o <c>Trocar</c> reconfere tudo no banco. Quem já usou o teste grátis recebe <c>DiasGratis</c> nulo (plano 35).
    /// <c>BloqueadoAtePagar</c> (plano 37): a conta entraria bloqueada naquele plano. Sem log por chamada.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Planos(CancellationToken cancellationToken)
    {
        try
        {
            var conta = await _fotografoEscopo.ObterContaAsync(cancellationToken);
            var testeUsado = await _db.Assinantes.AsNoTracking()
                .AnyAsync(a => a.Id == conta.AssinanteId && a.ASS_TESTE_USADO, cancellationToken);

            var planos = await _vitrineConsulta.ListarIndividuaisAsync(cancellationToken);

            var hoje = DateOnly.FromDateTime(DateTime.Now);
            var dias = TesteGratisRegra.ObterDiasGratis(_configuration);
            var bloqueados = await _acessoConta.PlanosQueEntrariamBloqueadosAsync(conta.AssinanteId,
                [.. planos.Select(p => new PlanoParaEntrar(p.Id, p.PLA_VALOR, p.PLA_RECORRENCIA,
                    TesteGratisRegra.TesteAoPassarDoGratuito(testeUsado, p.Id, p.PLA_VALOR, hoje, dias)))],
                cancellationToken);

            // Cópias: os itens são os guardados no cache da vitrine pública
            return Ok(planos.Select(p => p.ParaUpgrade(testeUsado, bloqueados.Contains(p.Id))).ToList());
        }
        catch (AssinanteSemVinculoException)
        {
            return SemVinculo();
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>Módulos marcados no plano Gratuito (aparecem no menu com cadeado; não liberam o uso). Vazio fora do Gratuito.</summary>
    [HttpGet]
    public async Task<IActionResult> Modulos(CancellationToken cancellationToken)
    {
        try
        {
            var acesso = await _modulosAcesso.ObterCadeadosAsync(cancellationToken);
            return Ok(new ModulosCadeadoResponse
            {
                PlanoNome = acesso.PlanoNome,
                ModulosComCadeado = [.. acesso.Modulos.OrderBy(m => (int)m)]
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Passa a própria conta do Gratuito para um plano Individual pago, numa transação: tipo, plano, teste grátis (se o plano tiver) e role
    /// Fotografo -> Assinante. A sessão cai depois do commit (novo login). <c>ASS_CPF_CNPJ</c> não é tocado. Plano 35: quem já usou o teste
    /// recebe <c>ASS_TESTE_ATE</c> = ontem (nunca nulo, que seria "Sem prazo") e <c>DiasGratis</c> nulo.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Trocar([FromBody] TrocarPlanoModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            // 1. Plano informado
            if (model.PlanoId is null || model.PlanoId == Guid.Empty)
                throw new Exception(MsgEscolhaPlano);
            var planoId = model.PlanoId.Value;

            // 2. Conta (tenant do banco) e situação: tem de estar no Gratuito
            var conta = await _fotografoEscopo.ObterContaAsync(cancellationToken);
            var assinante = await _db.Assinantes.FirstOrDefaultAsync(a => a.Id == conta.AssinanteId, cancellationToken)
                ?? throw new AssinanteSemVinculoException();
            if (assinante.ASS_TIPO != TipoAssinante.Fotografo || assinante.ASS_PLANO_ID != PlanosPadrao.GratuitoId)
                throw new Exception(MsgNaoEstaNoGratuito);

            // 3. Plano lido no banco (nunca no VitrineCache): ativo, na landing, Individual e que não seja o Gratuito
            var plano = await _db.Planos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == planoId
                    && p.PLA_ATIVO && p.PLA_MOSTRAR_LANDING && p.PLA_TIPO == TipoPlano.Individual && p.Id != PlanosPadrao.GratuitoId,
                cancellationToken) ?? throw new Exception(MsgPlanoIndisponivel);

            // 4. Usuários da conta (rastreados: o UserManager grava a role na mesma transação)
            var usuarios = await _db.Users.Where(u => u.AssinanteId == assinante.Id)
                .OrderBy(u => u.CreatedAt).ToListAsync(cancellationToken);
            if (usuarios.Count == 0) throw new Exception(MsgSemUsuario);

            // 5. Tipo, plano, role e tipos de evento padrão; depois o teste grátis (só se o plano tem teste) e o commit
            await _planoTroca.PassarParaPlanoComContaAsync(assinante, usuarios, plano, cancellationToken);

            int? diasGratis = null;
            var dias = TesteGratisRegra.ObterDiasGratis(_configuration);
            var comTeste = !assinante.ASS_TESTE_USADO && TesteGratisRegra.PlanoTemTeste(plano.Id, plano.PLA_VALOR);
            assinante.ASS_TESTE_ATE = TesteGratisRegra.TesteAoPassarDoGratuito(assinante.ASS_TESTE_USADO, plano.Id, plano.PLA_VALOR,
                DateOnly.FromDateTime(DateTime.Now), dias);
            if (comTeste)
            {
                diasGratis = dias;
                assinante.ASS_TESTE_USADO = true;
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            // 6. Só depois do commit: a revalidação seguinte já enxerga a role nova (sessão cai, novo login)
            foreach (var usuario in usuarios)
                _sessaoCache.Invalidar(usuario.Id);
            _acessoCache.Invalidar(assinante.Id);

            // 7. Log sem dados pessoais
            _logger.LogInformation("Conta Gratuito passou para plano pago. AssinanteId={AssinanteId} PlanoId={PlanoId} ComTeste={ComTeste}",
                assinante.Id, plano.Id, diasGratis is not null);

            return Ok(new TrocarPlanoResponse { PlanoNome = plano.PLA_NOME, DiasGratis = diasGratis });
        }
        catch (AssinanteSemVinculoException)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return SemVinculo();
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }
}
