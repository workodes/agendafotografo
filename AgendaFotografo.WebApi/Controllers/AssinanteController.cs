using System.Text.RegularExpressions;
using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models;
using AgendaFotografo.WebApi.Models.Assinantes;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.Assinantes;
using AgendaFotografo.WebApi.Services.CurrentUser;
using AgendaFotografo.WebApi.Services.Security;
using AgendaFotografo.WebApi.Validators.Assinante;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Gestão de assinantes (back-office, só Admin). Criar grava o assinante e o usuário de login (perfil Assinante, senha temporária)
/// na mesma transação: UserManager, IBaseRepository e IUnitOfWork usam o MESMO EfDbContext scoped. Não há exclusão: só Inativar/Ativar.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class AssinanteController(
    IBaseRepository<Assinante> repAssinante,
    IUnitOfWork unitOfWork,
    UserManager<Usuario> userManager,
    EfDbContext db,
    SessaoUsuarioCache sessaoCache,
    ICurrentUser currentUser,
    AssinanteCadastro cadastro,
    AssinantePlanoTroca planoTroca,
    AsaasClientes asaasClientes,
    AsaasSettings asaasSettings,
    AcessoContaCache acessoCache,
    AcessoConta acessoConta,
    Assinaturas assinaturas,
    ILogger<AssinanteController> logger) : AgendaFotografoController
{
    private readonly IBaseRepository<Assinante> _repAssinante = repAssinante;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly UserManager<Usuario> _userManager = userManager;
    private readonly EfDbContext _db = db;
    private readonly SessaoUsuarioCache _sessaoCache = sessaoCache;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly AssinanteCadastro _cadastro = cadastro;
    private readonly AssinantePlanoTroca _planoTroca = planoTroca;
    private readonly AsaasClientes _asaasClientes = asaasClientes;
    private readonly AsaasSettings _asaasSettings = asaasSettings;
    private readonly AcessoContaCache _acessoCache = acessoCache;
    private readonly AcessoConta _acessoConta = acessoConta;
    private readonly Assinaturas _assinaturas = assinaturas;
    private readonly ILogger<AssinanteController> _logger = logger;

    private const int PageSizeMaximo = 100;

    private const string MsgIdObrigatorio = "Id é obrigatório";
    private const string MsgNaoEncontrado = "Assinante não encontrado";
    private const string MsgEmailDuplicado = AssinanteCadastro.MsgEmailDuplicado;
    private const string MsgSemUsuario = "Assinante sem usuário de acesso.";
    private const string MsgFalhaGravar = "Não foi possível salvar o assinante. Tente novamente.";
    private const string MsgPlanoNaoEncontrado = "Plano não encontrado.";
    private const string MsgPlanoInativo = "Plano inativo.";
    private const string MsgEscolhaPlano = "Escolha o plano.";
    private const string MsgGratuitoSemDocumento = "Para deixar a conta como Gratuito, preencha antes o CPF/CNPJ na ficha.";
    private const string MsgGratuitoSoPeloSite = "A conta Gratuito é criada só pelo cadastro do site.";
    private const string MsgAsaasNaoAtualizado = "Ficha salva, mas o Asaas não foi atualizado. Salve de novo em alguns minutos.";
    private const string MsgAsaasClienteInexistente =
        "Ficha salva. O cadastro desta conta não existe mais no Asaas e será refeito quando ela clicar em Continuar em Minha assinatura.";
    private const string MsgDocumentoMudou =
        "O CPF/CNPJ desta conta mudou depois que a ficha foi aberta. Abra a ficha de novo antes de salvar.";

    // =====================================================================================================
    // Consultas
    // =====================================================================================================

    /// <summary>
    /// Lista paginada. Ativo: "true" (padrão, só ativos), "false" (só bloqueados) ou "todos"; outro valor = 400. Pagamento (plano 37):
    /// <see cref="FiltroPagamento"/>, opcional, combinado com a busca e a situação; outro valor = 400.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken, int page = 1, int pageSize = 25,
        string? busca = null, string? ativo = "true", int? pagamento = null)
    {
        try
        {
            page = Math.Max(page, 1);
            pageSize = pageSize < 1 ? 25 : Math.Min(pageSize, PageSizeMaximo);

            bool? filtroAtivo;
            if (string.IsNullOrWhiteSpace(ativo))
                filtroAtivo = true;
            else if (ativo.Trim().Equals("todos", StringComparison.OrdinalIgnoreCase))
                filtroAtivo = null;
            else if (bool.TryParse(ativo.Trim(), out var valorAtivo))
                filtroAtivo = valorAtivo;
            else
                throw new Exception("Filtro de status inválido");

            if (pagamento is { } valor && !Enum.IsDefined((FiltroPagamento)valor))
                throw new Exception("Filtro de pagamento inválido");

            var assinantes = _repAssinante.SelectContext().AsNoTracking();

            if (filtroAtivo is not null)
                assinantes = assinantes.Where(x => x.ASS_ATIVO == filtroAtivo.Value);

            if (!string.IsNullOrWhiteSpace(busca))
            {
                var termo = busca.Trim();
                // Só busca por CPF/CNPJ quando o termo, sem pontuação/espaços (. / - espaço), tem apenas dígitos
                var semPontuacao = Regex.Replace(termo, @"[.\-/\s]", "");
                var soDigitos = semPontuacao.Length > 0 && semPontuacao.All(char.IsAsciiDigit);
                if (soDigitos)
                    assinantes = assinantes.Where(x =>
                        x.ASS_NOME.Contains(termo) ||
                        x.ASS_EMAIL.Contains(termo) ||
                        (x.ASS_CPF_CNPJ != null && x.ASS_CPF_CNPJ.Contains(semPontuacao)));
                else
                    assinantes = assinantes.Where(x => x.ASS_NOME.Contains(termo) || x.ASS_EMAIL.Contains(termo));
            }

            if (pagamento is not null)
                assinantes = await FiltrarPorPagamentoAsync(assinantes, (FiltroPagamento)pagamento.Value, cancellationToken);

            // Left join com o usuário de login do assinante (ExigirTrocaSenha e LastLogin)
            var query = from a in assinantes
                        from u in _db.Users.AsNoTracking().Where(x => x.AssinanteId == a.Id).DefaultIfEmpty()
                        select new { a, u };

            var total = await query.CountAsync(cancellationToken);
            var dados = await query
                .OrderBy(x => x.a.ASS_NOME).ThenBy(x => x.a.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new AssinanteListItem
                {
                    Id = x.a.Id,
                    ASS_NOME = x.a.ASS_NOME,
                    ASS_EMAIL = x.a.ASS_EMAIL,
                    ASS_TELEFONE = x.a.ASS_TELEFONE,
                    ASS_CPF_CNPJ = x.a.ASS_CPF_CNPJ,
                    ASS_ATIVO = x.a.ASS_ATIVO,
                    ASS_TESTE_ATE = x.a.ASS_TESTE_ATE,
                    ASS_ORIGEM = x.a.ASS_ORIGEM,
                    ASS_TIPO = x.a.ASS_TIPO,
                    ASS_PLANO_ID = x.a.ASS_PLANO_ID,
                    PlanoNome = x.a.Plano != null ? x.a.Plano.PLA_NOME : null,
                    ExigirTrocaSenha = x.u != null && x.u.ExigirTrocaSenha,
                    LastLogin = x.u != null ? x.u.LastLogin : null
                })
                .ToListAsync(cancellationToken);

            // Assinatura (plano 34): uma consulta só para a página inteira
            var ids = dados.Select(x => x.Id).ToList();
            var assinaturas = await LinhasAtuaisAsync(ids, cancellationToken);
            // Bloqueio por pagamento e pendência (plano 37): também uma leitura só para a página
            var acessos = await _acessoConta.AvaliarParaAdminAsync(ids, cancellationToken);
            var pendencias = await PendenciasAsync(ids, cancellationToken);

            // Dias restantes do teste: calculado depois de ler a página, nunca no SQL
            var hoje = DateOnly.FromDateTime(DateTime.Now);
            foreach (var item in dados)
            {
                // Fotógrafo não tem teste grátis (plano 21): nunca devolve prazo, mesmo que ainda exista no banco
                if (item.ASS_TIPO == TipoAssinante.Fotografo) item.ASS_TESTE_ATE = null;
                item.TesteDiasRestantes = TesteGratis.DiasRestantes(item.ASS_TESTE_ATE, hoje);

                var (linha, pagoAte) = assinaturas.GetValueOrDefault(item.Id);
                item.AssinaturaStatus = linha?.ASN_STATUS;
                item.AssinaturaPagamento = AssinaturaExibicao.Pagamento(linha, hoje, pagoAte);
                item.AssinaturaPagoAte = pagoAte;
                item.AssinaturaPrimeiraCobranca = linha?.ASN_PRIMEIRA_COBRANCA;
                (item.AcessoPagamento, item.AcessoMotivo) = BloqueioParaAdmin(acessos.GetValueOrDefault(item.Id));
                item.AssinaturaPendencia = pendencias.GetValueOrDefault(item.Id);
            }

            return Ok(new PaginatedResponse<AssinanteListItem>
            {
                TotalCount = total,
                Page = page,
                PageSize = pageSize,
                Data = dados
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var assinante = await _repAssinante.SelectContext().AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assinante is null) return NotFound(MsgNaoEncontrado);

            var usuario = await _db.Users.AsNoTracking()
                .Where(x => x.AssinanteId == id).OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            return Ok(await ComAssinaturaAsync(
                ParaModel(assinante, usuario, await ObterNomePlanoAsync(assinante.ASS_PLANO_ID, cancellationToken)), cancellationToken));
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    // =====================================================================================================
    // Criar / Atualizar
    // =====================================================================================================

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] AssinanteModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            Normalizar(model);
            var error = ValidationHelper.ValidateModel(model, new AssinanteValidator());
            if (error is not null) { await _unitOfWork.RollbackAsync(cancellationToken); return BadRequest(error); }

            // Plano 26: o Admin não cria conta Gratuito (é só pelo cadastro do site)
            if (model.ASS_PLANO_ID == PlanosPadrao.GratuitoId)
                throw new Exception(MsgGratuitoSoPeloSite);

            // Plano 24: vazio = plano do autocadastro; informado tem de existir e estar ativo
            var plano = await ObterPlanoParaAtribuirAsync(model.ASS_PLANO_ID, null, cancellationToken);

            var senha = SenhaTemporaria.Gerar();
            var (assinante, usuario) = await _cadastro.CriarAsync(new AssinanteCadastroDados
            {
                Nome = model.ASS_NOME,
                Email = model.ASS_EMAIL,
                Telefone = model.ASS_TELEFONE,
                CpfCnpj = model.ASS_CPF_CNPJ,
                Tipo = TipoAssinante.Coordenador, // o Admin não cria fotógrafo; ASS_TIPO do body é ignorado
                PlanoId = plano.Id,
                Origem = OrigemAssinante.Admin,
                TesteAte = model.ASS_TESTE_ATE,
                EmailConfirmado = true,
                ExigirTrocaSenha = true
            }, senha, null, cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            _logger.LogInformation("Assinante criado. AtorId={AtorId} AssinanteId={AssinanteId}",
                _currentUser.UserIdentity.Id, assinante.Id);

            MarcarSemCache();
            return Ok(new AssinanteSenhaTemporariaResponse
            {
                Assinante = ParaModel(assinante, usuario, plano.PLA_NOME),
                SenhaTemporaria = senha
            });
        }
        catch (DbUpdateException ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            var duplicidade = AssinanteCadastro.EhDuplicidade(ex);
            if (!duplicidade)
                _logger.LogError(ex, "Falha ao gravar assinante. AtorId={AtorId}", _currentUser.UserIdentity.Id);
            return BadRequest(duplicidade ? MsgEmailDuplicado : MsgFalhaGravar);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Passar o teste para "Sem prazo" é recusado com assinatura vigente (plano 37). Data nova, de hoje em diante, limpa o último aviso.
    /// Altera nome, CPF/CNPJ, e-mail, telefone e ASS_TESTE_ATE (ignora ASS_ATIVO, ASS_ORIGEM e ASS_TIPO). E-mail e nome acompanham o usuário de
    /// login. Ficha antiga não apaga nem troca o CPF/CNPJ que mudou depois (<c>DocumentoAoAbrir</c>). Depois do commit, atualiza o cliente no Asaas, se houver (plano 32); a falha não muda o 200 e vem em <c>AvisoAsaas</c>.
    /// </summary>
    [HttpPut]
    public async Task<IActionResult> Atualizar([FromBody] AssinanteModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        // Antes da transação (chama o Asaas): só quando a data vira "Sem prazo" (plano 37)
        IDisposable? travada;
        try
        {
            travada = await TravarSeViraSemPrazoAsync(model, cancellationToken);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }

        using var trava = travada;
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            Normalizar(model);
            var error = ValidationHelper.ValidateModel(model, new AssinanteValidator());
            if (error is not null) { await _unitOfWork.RollbackAsync(cancellationToken); return BadRequest(error); }

            if (model.Id is null || model.Id == Guid.Empty)
                throw new Exception(MsgIdObrigatorio);

            // Entidades rastreadas: só as colunas alteradas vão no UPDATE (sem Update*)
            var assinante = await _repAssinante.SelectContext().FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken);
            if (assinante is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            // Plano 32: a própria conta também grava o documento. Se ele mudou depois que a ficha foi aberta (campo ausente = aberta
            // vazia), só passa quem envia o valor que já está no banco
            var documentoLido = assinante.ASS_CPF_CNPJ;
            var documentoNoBanco = AssinanteCadastro.SomenteDigitosOuNulo(documentoLido);
            if (documentoNoBanco != AssinanteCadastro.SomenteDigitosOuNulo(model.DocumentoAoAbrir)
                && documentoNoBanco != model.ASS_CPF_CNPJ)
                throw new Exception(MsgDocumentoMudou);

            var usuario = await _db.Users.Where(x => x.AssinanteId == assinante.Id).OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            // Fotógrafo não tem teste grátis (plano 21): o prazo do body é ignorado e grava nulo (decidido pelo tipo do banco)
            if (assinante.ASS_TIPO == TipoAssinante.Fotografo) model.ASS_TESTE_ATE = null;

            // Conta de fotógrafo: CPF/CNPJ obrigatório, CPF ou CNPJ válido (o ASS_TIPO do body é ignorado; vale o do banco)
            if (assinante.ASS_TIPO == TipoAssinante.Fotografo)
            {
                var erroCpf = ValidationHelper.ValidateModel(model, new AssinanteFotografoValidator());
                if (erroCpf is not null) throw new Exception(erroCpf);
            }

            // Só diferença de caixa não conta como mudança
            var emailMudou = !string.Equals(assinante.ASS_EMAIL, model.ASS_EMAIL, StringComparison.OrdinalIgnoreCase)
                || (usuario is not null && !string.Equals(usuario.Email, model.ASS_EMAIL, StringComparison.OrdinalIgnoreCase));
            if (emailMudou && await _cadastro.EmailEmUsoAsync(model.ASS_EMAIL, usuario?.Id, cancellationToken))
                throw new Exception(MsgEmailDuplicado);
            if (emailMudou && usuario is not null)
                await _cadastro.ValidarLoginIdentityAsync(usuario.Id, model.ASS_EMAIL);
            await _cadastro.GarantirCpfCnpjUnicoAsync(model.ASS_CPF_CNPJ, assinante.Id, cancellationToken);

            // Fecha a janela entre a leitura e a gravação: se o documento vai mudar, só grava se o banco ainda tiver o valor lido
            // (o comando trava a linha até o commit). Se não vai mudar, o EF não grava a coluna
            if (documentoLido != model.ASS_CPF_CNPJ)
            {
                var linhas = await _db.Assinantes.Where(x => x.Id == assinante.Id && x.ASS_CPF_CNPJ == documentoLido)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.ASS_CPF_CNPJ, model.ASS_CPF_CNPJ), cancellationToken);
                if (linhas == 0) throw new Exception(MsgDocumentoMudou);
            }

            // O SaveChanges abaixo grava o mesmo documento de novo e preenche o UpdatedAt pelo interceptor
            Aplicar(assinante, model);

            var usuarioMudou = false;
            if (usuario is not null)
            {
                if (usuario.FullName != model.ASS_NOME) { usuario.FullName = model.ASS_NOME; usuarioMudou = true; }
                if (emailMudou)
                {
                    // Troca o login junto, sem SetEmailAsync (ele zeraria EmailConfirmed e renovaria o SecurityStamp)
                    usuario.Email = model.ASS_EMAIL;
                    usuario.UserName = model.ASS_EMAIL;
                    usuario.NormalizedEmail = _userManager.NormalizeEmail(model.ASS_EMAIL);
                    usuario.NormalizedUserName = _userManager.NormalizeName(model.ASS_EMAIL);
                    usuarioMudou = true;
                }
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            if (usuario is not null && usuarioMudou) _sessaoCache.Invalidar(usuario.Id);
            _acessoCache.Invalidar(assinante.Id);

            _logger.LogInformation("Assinante atualizado. AtorId={AtorId} AssinanteId={AssinanteId}",
                _currentUser.UserIdentity.Id, assinante.Id);

            // A atualização do cliente usa a mesma trava: soltar antes
            trava?.Dispose();

            // Depois do commit (nenhuma transação aberta) e em todo salvar, mesmo sem mudança: salvar de novo é a repetição
            var asaas = await _asaasClientes.AtualizarAsync(assinante.Id);

            var resposta = await ComAssinaturaAsync(
                ParaModel(assinante, usuario, await ObterNomePlanoAsync(assinante.ASS_PLANO_ID, cancellationToken)), cancellationToken);
            resposta.AvisoAsaas = asaas switch
            {
                ResultadoFichaAsaas.Falhou => MsgAsaasNaoAtualizado,
                ResultadoFichaAsaas.ClienteInexistente => MsgAsaasClienteInexistente,
                _ => null
            };
            return Ok(resposta);
        }
        catch (DbUpdateException ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            var duplicidade = AssinanteCadastro.EhDuplicidade(ex);
            if (!duplicidade)
                _logger.LogError(ex, "Falha ao gravar assinante. AtorId={AtorId}", _currentUser.UserIdentity.Id);
            return BadRequest(duplicidade ? MsgEmailDuplicado : MsgFalhaGravar);
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    // =====================================================================================================
    // Bloquear / reativar / redefinir acesso
    // =====================================================================================================

    /// <summary>
    /// Bloqueia o assinante (ASS_ATIVO = false). Idempotente. A sessão dos usuários dele cai na hora. Com assinatura vigente é recusado
    /// (plano 37).
    /// </summary>
    [HttpPost]
    public Task<IActionResult> Inativar(Guid id, CancellationToken cancellationToken)
        => AlterarSituacaoAsync(id, false, "Assinante bloqueado", cancellationToken);

    /// <summary>Reativa o assinante (ASS_ATIVO = true). Idempotente.</summary>
    [HttpPost]
    public Task<IActionResult> Ativar(Guid id, CancellationToken cancellationToken)
        => AlterarSituacaoAsync(id, true, "Assinante reativado", cancellationToken);

    /// <summary>
    /// Gera nova senha temporária para o usuário do assinante, exige a troca no próximo acesso e zera o bloqueio por tentativas.
    /// Funciona mesmo com o assinante bloqueado. Não derruba a sessão já aberta (o JWT não confere o SecurityStamp).
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> RedefinirAcesso(Guid id, CancellationToken cancellationToken)
    {
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assinante = await _repAssinante.SelectContext().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assinante is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            var usuario = await _db.Users.Where(x => x.AssinanteId == id).OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new Exception(MsgSemUsuario);
            if (!await _userManager.IsInRoleAsync(usuario, RoleNames.Assinante)
                && !await _userManager.IsInRoleAsync(usuario, RoleNames.Fotografo))
                throw new Exception(MsgSemUsuario);

            var senha = SenhaTemporaria.Gerar();
            usuario.ExigirTrocaSenha = true;

            // ResetPasswordAsync grava a nova senha e o ExigirTrocaSenha (mesma entidade rastreada)
            var token = await _userManager.GeneratePasswordResetTokenAsync(usuario);
            var redefiniu = await _userManager.ResetPasswordAsync(usuario, token, senha);
            if (!redefiniu.Succeeded) throw new Exception("Não foi possível redefinir o acesso. Tente novamente.");

            // Zera o bloqueio por tentativas (SetLockoutEndDateAsync exige o lockout habilitado)
            if (!usuario.LockoutEnabled)
            {
                var habilitou = await _userManager.SetLockoutEnabledAsync(usuario, true);
                if (!habilitou.Succeeded) throw new Exception("Não foi possível redefinir o acesso. Tente novamente.");
            }
            var zerou = await _userManager.ResetAccessFailedCountAsync(usuario);
            if (!zerou.Succeeded) throw new Exception("Não foi possível redefinir o acesso. Tente novamente.");
            var liberou = await _userManager.SetLockoutEndDateAsync(usuario, null);
            if (!liberou.Succeeded) throw new Exception("Não foi possível redefinir o acesso. Tente novamente.");

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);
            _sessaoCache.Invalidar(usuario.Id);

            // Nunca registra a senha
            _logger.LogInformation("Acesso do assinante redefinido. AtorId={AtorId} AssinanteId={AssinanteId} AlvoId={AlvoId}",
                _currentUser.UserIdentity.Id, id, usuario.Id);

            MarcarSemCache();
            return Ok(new AssinanteSenhaTemporariaResponse
            {
                Assinante = await ComAssinaturaAsync(
                    ParaModel(assinante, usuario, await ObterNomePlanoAsync(assinante.ASS_PLANO_ID, cancellationToken)), cancellationToken),
                SenhaTemporaria = senha
            });
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    // =====================================================================================================
    // Assinatura (plano 37)
    // =====================================================================================================

    /// <summary>
    /// Cancela a assinatura da conta pelo mesmo método de "Minha assinatura": só grava Cancelada com a remoção confirmada no Asaas. Vale
    /// também para conta bloqueada ou Gratuito. Depois, fecha o Checkout que ainda poderia ser pago; sem prova do fechamento, devolve erro.
    /// Não dá erro se não houver o que cancelar.
    /// </summary>
    [HttpPost]
    public Task<IActionResult> CancelarAssinatura(Guid id, CancellationToken cancellationToken)
        => AgirNaAssinaturaAsync(id, CancelarEFecharCheckoutAsync, "Assinatura cancelada pelo Admin", cancellationToken);

    /// <summary>Confere a conta no Asaas agora, pelo mesmo método de "Minha assinatura".</summary>
    [HttpPost]
    public Task<IActionResult> ConferirAssinatura(Guid id, CancellationToken cancellationToken)
        => AgirNaAssinaturaAsync(id, _assinaturas.ConferirAsync, "Assinatura conferida pelo Admin", cancellationToken);

    private async Task CancelarEFecharCheckoutAsync(Guid id, CancellationToken cancellationToken)
    {
        await _assinaturas.CancelarAsync(id, cancellationToken);
        // Só um Checkout aberto não é assinatura: sem fechar, ele ainda poderia ser pago (a trava é solta em seguida)
        using var trava = await _assinaturas.TravarSemAssinaturaAsync(id, cancellationToken);
    }

    private async Task<IActionResult> AgirNaAssinaturaAsync(Guid id, Func<Guid, CancellationToken, Task> acao, string logMensagem,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var assinante = await _repAssinante.SelectContext().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assinante is null) return NotFound(MsgNaoEncontrado);

            await acao(id, cancellationToken);
            _logger.LogInformation("{Mensagem}. AtorId={AtorId} AssinanteId={AssinanteId}",
                logMensagem, _currentUser.UserIdentity.Id, id);

            var usuario = await _db.Users.AsNoTracking().Where(x => x.AssinanteId == id).OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            return Ok(await ComAssinaturaAsync(
                ParaModel(assinante, usuario, await ObterNomePlanoAsync(assinante.ASS_PLANO_ID, cancellationToken)), cancellationToken));
        }
        catch (Exception ex)
        {
            var mensagem = ErrorHelper.Seguro(ex, _logger);
            return BadRequest(Assinaturas.TextoParaAdmin(mensagem));
        }
    }

    // =====================================================================================================
    // Plano da conta (plano 24)
    // =====================================================================================================

    /// <summary>
    /// Troca o plano da conta, numa transação só (ASS_TIPO, ASS_PLANO_ID e role). O plano é obrigatório, tem de existir e estar ativo (a não
    /// ser o atual). Plano Gratuito (<c>PlanosPadrao.GratuitoId</c>, plano 26) = ASS_TIPO 2, role Fotografo e sem teste (exige CPF/CNPJ válido
    /// já gravado). Outro plano = ASS_TIPO 1 e role Assinante; ao sair do Gratuito, cria os tipos de evento padrão se a conta não tiver nenhum.
    /// Depois do commit, invalida a sessão de cada usuário da conta (com troca de role a sessão cai por 401; só troca de plano vale na
    /// requisição seguinte). Mudar de plano com assinatura vigente é recusado (plano 37).
    /// </summary>
    [HttpPut]
    public async Task<IActionResult> AlterarPlano([FromBody] AssinantePlanoModel model, CancellationToken cancellationToken)
    {
        if (model is null) return BadRequest("Dados inválidos.");

        // Antes da transação (chama o Asaas): só se o plano muda (plano 37)
        IDisposable? travada;
        try
        {
            travada = await TravarSeMudaDePlanoAsync(model, cancellationToken);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }

        // Solta depois do commit (ou do rollback)
        using var trava = travada;
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (model.Id == Guid.Empty)
                throw new Exception(MsgIdObrigatorio);

            var assinante = await _repAssinante.SelectContext().FirstOrDefaultAsync(x => x.Id == model.Id, cancellationToken);
            if (assinante is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            // Usuários rastreados (o UserManager grava a role na mesma transação)
            var usuarios = await _db.Users.Where(u => u.AssinanteId == assinante.Id)
                .OrderBy(u => u.CreatedAt).ToListAsync(cancellationToken);
            if (usuarios.Count == 0) throw new Exception(MsgSemUsuario);
            foreach (var usuario in usuarios)
            {
                if (!await _userManager.IsInRoleAsync(usuario, RoleNames.Assinante)
                    && !await _userManager.IsInRoleAsync(usuario, RoleNames.Fotografo))
                    throw new Exception(MsgSemUsuario);
            }

            if (model.ASS_PLANO_ID is null || model.ASS_PLANO_ID == Guid.Empty)
                throw new Exception(MsgEscolhaPlano);

            var plano = await ObterPlanoParaAtribuirAsync(model.ASS_PLANO_ID, assinante.ASS_PLANO_ID, cancellationToken);
            var gratuito = plano.Id == PlanosPadrao.GratuitoId;

            if (gratuito)
            {
                ConferirDocumentoDoGratuito(assinante.ASS_CPF_CNPJ);

                assinante.ASS_TIPO = TipoAssinante.Fotografo;
                assinante.ASS_PLANO_ID = plano.Id; // invariante do plano 26: ASS_TIPO = 2 se e somente se ASS_PLANO_ID = GratuitoId
                assinante.ASS_TESTE_ATE = null; // Gratuito não tem teste (plano 21)

                foreach (var usuario in usuarios)
                    await _planoTroca.TrocarRoleAsync(usuario, RoleNames.Assinante, RoleNames.Fotografo);
            }
            else
            {
                // Tipo, plano, role e tipos de evento padrão (ponto único, plano 27). ASS_TESTE_ATE não muda: o Admin dá teste pela ficha
                await _planoTroca.PassarParaPlanoComContaAsync(assinante, usuarios, plano, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitAsync(cancellationToken);

            // Só depois do commit: a revalidação seguinte já enxerga a role e o plano novos
            foreach (var usuario in usuarios)
                _sessaoCache.Invalidar(usuario.Id);
            _acessoCache.Invalidar(assinante.Id);

            _logger.LogInformation("Plano do assinante alterado. AtorId={AtorId} AssinanteId={AssinanteId} PlanoId={PlanoId}",
                _currentUser.UserIdentity.Id, assinante.Id, assinante.ASS_PLANO_ID);

            return Ok(await ComAssinaturaAsync(ParaModel(assinante, usuarios[0], plano.PLA_NOME), cancellationToken));
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Plano a atribuir: vazio = plano do autocadastro; tem de existir ("Plano não encontrado.") e estar ativo ("Plano inativo."), a não ser
    /// que seja o plano atual da conta.
    /// </summary>
    private async Task<Plano> ObterPlanoParaAtribuirAsync(Guid? planoId, Guid? planoAtual, CancellationToken cancellationToken)
    {
        var id = planoId is null || planoId == Guid.Empty ? PlanosPadrao.CoordenadorCompletoId : planoId.Value;
        var plano = await _db.Planos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new Exception(MsgPlanoNaoEncontrado);
        if (!plano.PLA_ATIVO && plano.Id != planoAtual)
            throw new Exception(MsgPlanoInativo);
        return plano;
    }

    private async Task<string?> ObterNomePlanoAsync(Guid? planoId, CancellationToken cancellationToken)
        => planoId is null ? null
            : await _db.Planos.AsNoTracking().Where(p => p.Id == planoId).Select(p => p.PLA_NOME).FirstOrDefaultAsync(cancellationToken);

    // =====================================================================================================
    // Auxiliares
    // =====================================================================================================

    private async Task<IActionResult> AlterarSituacaoAsync(Guid id, bool ativo, string logMensagem, CancellationToken cancellationToken)
    {
        // Antes da transação (chama o Asaas): só para bloquear quem está ativo (plano 37)
        IDisposable? travada = null;
        try
        {
            if (!ativo && await _db.Assinantes.AsNoTracking().AnyAsync(a => a.Id == id && a.ASS_ATIVO, cancellationToken))
                travada = await _assinaturas.TravarSemAssinaturaAsync(id, cancellationToken);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }

        using var trava = travada;
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var assinante = await _repAssinante.SelectContext().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (assinante is null)
            {
                await _unitOfWork.RollbackAsync(cancellationToken);
                return NotFound(MsgNaoEncontrado);
            }

            // Lê os usuários ANTES do commit: se a leitura falhar, nada é gravado e nenhuma sessão fica viva com estado trocado
            var usuarios = await _db.Users.AsNoTracking().Where(u => u.AssinanteId == id)
                .OrderBy(u => u.CreatedAt).ToListAsync(cancellationToken);

            if (assinante.ASS_ATIVO != ativo) // idempotente
            {
                assinante.ASS_ATIVO = ativo;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            await _unitOfWork.CommitAsync(cancellationToken);

            // Só depois do commit: a revalidação seguinte já enxerga o novo estado
            foreach (var usuario in usuarios)
                _sessaoCache.Invalidar(usuario.Id);

            _logger.LogInformation("{Mensagem}. AtorId={AtorId} AssinanteId={AssinanteId}",
                logMensagem, _currentUser.UserIdentity.Id, id);

            return Ok(await ComAssinaturaAsync(ParaModel(assinante, usuarios.FirstOrDefault(),
                await ObterNomePlanoAsync(assinante.ASS_PLANO_ID, cancellationToken)), cancellationToken));
        }
        catch (Exception ex)
        {
            await _unitOfWork.RollbackAsync(cancellationToken);
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Trava da conta quando a troca de plano muda mesmo o plano; nulo nos demais casos. O que já daria erro é recusado antes, para não fechar
    /// um Checkout à toa (o resto é conferido de novo dentro da transação).
    /// </summary>
    private async Task<IDisposable?> TravarSeMudaDePlanoAsync(AssinantePlanoModel model, CancellationToken cancellationToken)
    {
        if (model.ASS_PLANO_ID is not { } novo || novo == Guid.Empty) return null;
        var atual = await _db.Assinantes.AsNoTracking().Where(a => a.Id == model.Id)
            .Select(a => new { a.ASS_PLANO_ID, a.ASS_CPF_CNPJ })
            .FirstOrDefaultAsync(cancellationToken);
        if (atual is null || atual.ASS_PLANO_ID == novo) return null;

        await ObterPlanoParaAtribuirAsync(novo, atual.ASS_PLANO_ID, cancellationToken);
        if (novo == PlanosPadrao.GratuitoId) ConferirDocumentoDoGratuito(atual.ASS_CPF_CNPJ);

        return await _assinaturas.TravarSemAssinaturaAsync(model.Id, cancellationToken);
    }

    /// <summary>Trava da conta quando a ficha tira a data do teste ("Sem prazo"); nulo nos demais casos.</summary>
    private async Task<IDisposable?> TravarSeViraSemPrazoAsync(AssinanteModel model, CancellationToken cancellationToken)
    {
        if (model.ASS_TESTE_ATE is not null || model.Id is not { } id || id == Guid.Empty) return null;

        // Ficha inválida é recusada adiante, sem mexer no Asaas
        Normalizar(model);
        if (ValidationHelper.ValidateModel(model, new AssinanteValidator()) is not null) return null;

        var viraSemPrazo = await _db.Assinantes.AsNoTracking().AnyAsync(
            a => a.Id == id && a.ASS_TIPO != TipoAssinante.Fotografo && a.ASS_TESTE_ATE != null, cancellationToken);
        return viraSemPrazo ? await _assinaturas.TravarSemAssinaturaAsync(id, cancellationToken) : null;
    }

    /// <summary>O documento é o vínculo do Gratuito com as equipes (planos 20 e 23): tem de estar gravado e válido.</summary>
    private static void ConferirDocumentoDoGratuito(string? documento)
    {
        var erro = ValidationHelper.ValidateModel(new AssinanteModel { ASS_CPF_CNPJ = documento }, new AssinanteFotografoValidator());
        if (erro is not null) throw new Exception(MsgGratuitoSemDocumento);
    }

    /// <summary>Respostas com senha nunca podem ser guardadas em cache.</summary>
    private void MarcarSemCache()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
    }

    /// <summary>Trim em tudo; e-mail em minúsculas; CPF/CNPJ e telefone só com dígitos; vazio vira nulo. Campos somente de saída não são lidos.</summary>
    private static void Normalizar(AssinanteModel m)
    {
        m.ASS_NOME = (m.ASS_NOME ?? string.Empty).Trim();
        m.ASS_EMAIL = AssinanteCadastro.NormalizarEmail(m.ASS_EMAIL);
        m.ASS_CPF_CNPJ = AssinanteCadastro.SomenteDigitosOuNulo(m.ASS_CPF_CNPJ);
        m.ASS_TELEFONE = AssinanteCadastro.SomenteDigitosOuNulo(m.ASS_TELEFONE);
    }

    /// <summary>Aplica só os campos editáveis (nunca ASS_ATIVO nem ASS_ORIGEM).</summary>
    private static void Aplicar(Assinante a, AssinanteModel m)
    {
        a.ASS_NOME = m.ASS_NOME;
        a.ASS_CPF_CNPJ = m.ASS_CPF_CNPJ;
        a.ASS_EMAIL = m.ASS_EMAIL;
        a.ASS_TELEFONE = m.ASS_TELEFONE;
        // Prazo novo (de hoje em diante) gera aviso novo, mesmo com menos de 15 dias (plano 37)
        if (a.ASS_TESTE_ATE != m.ASS_TESTE_ATE && m.ASS_TESTE_ATE >= DateOnly.FromDateTime(DateTime.Now)) a.ASS_ULTIMO_AVISO = null;
        a.ASS_TESTE_ATE = m.ASS_TESTE_ATE; // data passada é permitida (encerra o teste); ASS_ORIGEM do body é sempre ignorado
        if (m.ASS_TESTE_ATE is not null) a.ASS_TESTE_USADO = true; // nunca volta a falso (plano 35)
    }

    /// <summary>
    /// Linha de assinatura que vale para cada conta (plano 34) e o maior "pago até" dela (plano 36), no ambiente do Asaas em uso, numa consulta
    /// só. Vazio com o pagamento desligado.
    /// </summary>
    private async Task<Dictionary<Guid, (Assinatura? Linha, DateOnly? PagoAte)>> LinhasAtuaisAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        if (_asaasSettings.Ambiente is not { } ambiente || ids.Count == 0) return [];

        var linhas = await _db.Assinaturas.AsNoTracking()
            .Where(l => ids.Contains(l.ASN_ASSINANTE_ID) && l.ASN_AMBIENTE == (int)ambiente)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(cancellationToken);

        return linhas.GroupBy(l => l.ASN_ASSINANTE_ID)
            .ToDictionary(g => g.Key, g => (AssinaturaExibicao.LinhaAtual([.. g]), g.Max(l => l.ASN_PAGO_ATE)));
    }

    private async Task<AssinanteModel> ComAssinaturaAsync(AssinanteModel model, CancellationToken cancellationToken)
    {
        var id = model.Id.GetValueOrDefault();
        var (linha, pagoAte) = (await LinhasAtuaisAsync([id], cancellationToken)).GetValueOrDefault(id);
        model.AssinaturaStatus = linha?.ASN_STATUS;
        model.AssinaturaPagamento = AssinaturaExibicao.Pagamento(linha, DateOnly.FromDateTime(DateTime.Now), pagoAte);
        model.AssinaturaPagoAte = pagoAte;
        model.AssinaturaPrimeiraCobranca = linha?.ASN_PRIMEIRA_COBRANCA;

        var acessos = await _acessoConta.AvaliarParaAdminAsync([id], cancellationToken);
        (model.AcessoPagamento, model.AcessoMotivo) = BloqueioParaAdmin(acessos.GetValueOrDefault(id));
        model.AssinaturaPendencia = (await PendenciasAsync([id], cancellationToken)).GetValueOrDefault(id);
        var ambiente = _acessoConta.AmbienteDoAdmin;
        model.AssinaturaConferidaEm = await _db.Assinaturas.AsNoTracking()
            .Where(l => l.ASN_ASSINANTE_ID == id && l.ASN_AMBIENTE == ambiente)
            .MaxAsync(l => l.ASN_CONFERIDA_EM, cancellationToken);
        return model;
    }

    /// <summary>
    /// Filtro "Pagamento" (plano 37). "Em atraso" segue o que a lista mostra (vazio com o pagamento desligado). "Bloqueadas" usa a regra do
    /// <see cref="AcessoConta"/>, avaliada em memória só para as contas que a busca e a situação deixaram. Os demais saem direto do banco.
    /// </summary>
    private async Task<IQueryable<Assinante>> FiltrarPorPagamentoAsync(IQueryable<Assinante> assinantes, FiltroPagamento filtro,
        CancellationToken cancellationToken)
    {
        switch (filtro)
        {
            case FiltroPagamento.EmAtraso:
            {
                if (_asaasSettings.Ambiente is not { } emUso) return assinantes.Where(a => false);
                var ambiente = (int)emUso;
                return assinantes.Where(a => _db.Assinaturas.Any(l => l.ASN_ASSINANTE_ID == a.Id && l.ASN_AMBIENTE == ambiente
                    && l.ASN_STATUS == StatusAssinatura.Atrasada));
            }
            case FiltroPagamento.Bloqueadas:
            {
                // Gratuito nunca é bloqueado: fica de fora já na consulta
                var candidatas = await assinantes.Where(a => a.ASS_TIPO != TipoAssinante.Fotografo).Select(a => a.Id)
                    .ToListAsync(cancellationToken);
                var bloqueadas = (await _acessoConta.AvaliarParaAdminAsync(candidatas, cancellationToken))
                    .Where(x => x.Value.Bloqueado).Select(x => x.Key).ToList();
                return assinantes.Where(a => bloqueadas.Contains(a.Id));
            }
            case FiltroPagamento.SemPrazo:
                return assinantes.Where(a => a.ASS_TIPO != TipoAssinante.Fotografo && a.ASS_TESTE_ATE == null);
            case FiltroPagamento.ComPendencia:
            {
                var ambiente = _acessoConta.AmbienteDoAdmin;
                return assinantes.Where(a => _db.Assinaturas.Any(l => l.ASN_ASSINANTE_ID == a.Id && l.ASN_AMBIENTE == ambiente
                    && l.ASN_PENDENCIA != null));
            }
            default:
                throw new Exception("Filtro de pagamento inválido");
        }
    }

    /// <summary>Pendência de cada conta (plano 37), numa consulta só; quem não vier não tem.</summary>
    private async Task<Dictionary<Guid, PendenciaAssinatura?>> PendenciasAsync(List<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return [];
        var ambiente = _acessoConta.AmbienteDoAdmin;
        var linhas = await _db.Assinaturas.AsNoTracking()
            .Where(l => ids.Contains(l.ASN_ASSINANTE_ID) && l.ASN_AMBIENTE == ambiente && l.ASN_PENDENCIA != null)
            .OrderByDescending(l => l.CreatedAt)
            .Select(l => new { l.ASN_ASSINANTE_ID, l.ASN_PENDENCIA })
            .ToListAsync(cancellationToken);
        return linhas.GroupBy(l => l.ASN_ASSINANTE_ID).ToDictionary(g => g.Key, g => g.First().ASN_PENDENCIA);
    }

    private (AcessoPagamento?, MotivoBloqueio?) BloqueioParaAdmin(Acesso? acesso)
        => acesso is not { Bloqueado: true } ? (null, null)
            : (_acessoConta.RegraAtiva ? AcessoPagamento.Bloqueado : AcessoPagamento.SeraBloqueado, acesso.Motivo);

    private static AssinanteModel ParaModel(Assinante a, Usuario? u, string? planoNome) => new()
    {
        Id = a.Id,
        ASS_NOME = a.ASS_NOME,
        ASS_CPF_CNPJ = a.ASS_CPF_CNPJ,
        ASS_EMAIL = a.ASS_EMAIL,
        ASS_TELEFONE = a.ASS_TELEFONE,
        ASS_ATIVO = a.ASS_ATIVO,
        // Fotógrafo não tem teste grátis (plano 21): prazo e dias restantes sempre nulos
        ASS_TESTE_ATE = a.ASS_TIPO == TipoAssinante.Fotografo ? null : a.ASS_TESTE_ATE,
        ASS_ORIGEM = a.ASS_ORIGEM,
        ASS_TIPO = a.ASS_TIPO,
        ASS_PLANO_ID = a.ASS_PLANO_ID,
        PlanoNome = a.ASS_PLANO_ID is null ? null : planoNome,
        TesteDiasRestantes = a.ASS_TIPO == TipoAssinante.Fotografo
            ? null
            : TesteGratis.DiasRestantes(a.ASS_TESTE_ATE, DateOnly.FromDateTime(DateTime.Now)),
        ExigirTrocaSenha = u?.ExigirTrocaSenha ?? false,
        LastLogin = u?.LastLogin,
        CreatedAt = a.CreatedAt
    };
}
