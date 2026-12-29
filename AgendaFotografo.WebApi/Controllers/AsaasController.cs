using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Constants;
using AgendaFotografo.Infra.Data.Context;
using AgendaFotografo.WebApi.Helpers;
using AgendaFotografo.WebApi.Models.Asaas;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.Assinantes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Conexão com o Asaas (plano 31) e avisos com erro (plano 37). Só Admin (anônimo = 401; Assinante e Fotografo = 403). Sem cache; resposta
/// <c>no-store</c>. Nenhum código do Asaas, link, documento ou chave sai nas respostas.
/// Responde 200 mesmo quando o Asaas recusa a chave: repassar o 401 derrubaria a sessão do Admin no SPA. A chave nunca sai na resposta.
/// </summary>
[Authorize(Roles = RoleNames.Admin)]
public class AsaasController(AsaasSettings settings, AsaasClient asaasClient, EfDbContext db, AcessoConta acessoConta,
    ILogger<AsaasController> logger) : AgendaFotografoController
{
    private const int MaximoDeAvisos = 50;
    private const int DiasDosAvisos = 30;

    private readonly EfDbContext _db = db;
    private readonly AcessoConta _acessoConta = acessoConta;
    private readonly AsaasSettings _settings = settings;
    private readonly AsaasClient _asaasClient = asaasClient;
    private readonly ILogger<AsaasController> _logger = logger;

    /// <summary>
    /// <c>{ Situacao, Ambiente, Mensagem, AvisosLigados, BloqueioLigado, UltimoAvisoEm }</c>. Só chama o Asaas quando há chave e a
    /// configuração passa na conferência.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var ultimoAviso = await _db.AsaasEventos.AsNoTracking().MaxAsync(x => x.CreatedAt, cancellationToken);
            OkObjectResult Resposta(SituacaoAsaas situacao, string mensagem, AmbienteAsaas? ambienteEmUso = null) =>
                Ok(new AsaasStatusResponse
                {
                    Situacao = situacao,
                    Ambiente = ambienteEmUso,
                    Mensagem = mensagem,
                    AvisosLigados = _settings.WebhookLigado,
                    // O que vale de fato: sem o pagamento configurado, ninguém é bloqueado
                    BloqueioLigado = _acessoConta.RegraAtiva,
                    UltimoAvisoEm = ultimoAviso
                });

            if (!_settings.Ligado)
                return Resposta(SituacaoAsaas.Desligado, "Pagamento desligado: a chave do Asaas não foi configurada.");

            if (_settings.ProblemaConfiguracao is { } problema)
                return Resposta(SituacaoAsaas.ConfiguracaoInvalida, problema);

            var ambiente = _settings.Ambiente!.Value;
            try
            {
                await _asaasClient.VerificarConexaoAsync(cancellationToken);
            }
            catch (AsaasException ex)
            {
                var (situacao, mensagem) = ex.Tipo switch
                {
                    AsaasTipoErro.ChaveRecusada => (SituacaoAsaas.ChaveRecusada, "O Asaas recusou a chave. Confira se ela está ativa ou gere outra."),
                    AsaasTipoErro.AcessoNegado => (SituacaoAsaas.AcessoNegado, "O Asaas negou o acesso. Confira as permissões da chave."),
                    AsaasTipoErro.LimiteAtingido => (SituacaoAsaas.LimiteAtingido, "Limite de consultas do Asaas atingido. Tente mais tarde."),
                    _ => (SituacaoAsaas.SemResposta, "O Asaas não respondeu como esperado. Tente de novo em alguns minutos.")
                };
                return Resposta(situacao, mensagem, ambiente);
            }

            return Resposta(SituacaoAsaas.Conectado, $"Asaas conectado ({AsaasSettings.Nome(ambiente)})", ambiente);
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>
    /// Os avisos com erro ou ainda pendentes dos últimos 30 dias, no máximo 50, do mais novo para o mais antigo (plano 37). A conta é achada
    /// pelo cliente do Asaas dentro do próprio SQL: o código não sai na resposta nem escrito no log do banco.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Avisos(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        try
        {
            var ambiente = _acessoConta.AmbienteDoAdmin;
            var desde = DateTime.Now.AddDays(-DiasDosAvisos);
            var avisos = await _db.AsaasEventos.AsNoTracking()
                .Where(x => x.CreatedAt >= desde && (x.AEV_PROCESSADO_EM == null || x.AEV_ERRO != null))
                .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
                .Take(MaximoDeAvisos)
                .Select(x => new
                {
                    x.CreatedAt,
                    x.AEV_TIPO,
                    x.AEV_ERRO,
                    x.AEV_PROCESSADO_EM,
                    x.AEV_PROXIMA_TENTATIVA,
                    Conta = _db.Assinantes
                        .Where(a => x.AEV_CLIENTE != null && a.ASS_ASAAS_AMBIENTE == ambiente && a.ASS_ASAAS_CLIENTE == x.AEV_CLIENTE)
                        .Select(a => (Guid?)a.Id).FirstOrDefault(),
                    ContaPelaAssinatura = _db.Assinaturas
                        .Where(l => x.AEV_CLIENTE != null && l.ASN_AMBIENTE == ambiente && l.ASN_CLIENTE == x.AEV_CLIENTE)
                        .Select(l => (Guid?)l.ASN_ASSINANTE_ID).FirstOrDefault()
                })
                .ToListAsync(cancellationToken);

            var ids = avisos.Select(x => x.Conta ?? x.ContaPelaAssinatura).OfType<Guid>().Distinct().ToList();
            var nomes = await _db.Assinantes.AsNoTracking().Where(a => ids.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => a.ASS_NOME, cancellationToken);

            return Ok(avisos.Select(x =>
            {
                var conta = x.Conta ?? x.ContaPelaAssinatura;
                return new AsaasAvisoItem
                {
                    RecebidoEm = x.CreatedAt,
                    Tipo = TipoExibivel(x.AEV_TIPO),
                    AssinanteId = conta,
                    AssinanteNome = conta is { } id ? nomes.GetValueOrDefault(id) : null,
                    Situacao = SituacaoDoAviso(x.AEV_PROCESSADO_EM, x.AEV_ERRO),
                    ProximaTentativa = x.AEV_PROXIMA_TENTATIVA
                };
            }).ToList());
        }
        catch (Exception ex)
        {
            return BadRequest(ErrorHelper.Seguro(ex, _logger));
        }
    }

    /// <summary>O nome do evento vem de fora: só sai se for um nome (letras maiúsculas, números e "_"), nunca um código ou endereço.</summary>
    private static string TipoExibivel(string tipo)
        => tipo.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_') ? tipo : string.Empty;

    private static SituacaoAviso SituacaoDoAviso(DateTime? processadoEm, string? erro)
        => processadoEm is null ? SituacaoAviso.Aguardando
            : erro switch
            {
                "ClienteDesconhecido" => SituacaoAviso.ClienteDesconhecido,
                nameof(ResultadoConferencia.Pendencia) => SituacaoAviso.Pendencia,
                "SemCliente" => SituacaoAviso.SemCliente,
                _ => SituacaoAviso.Falhou
            };
}
