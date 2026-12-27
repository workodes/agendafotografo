using System.Security.Cryptography;
using System.Text;
using AgendaFotografo.CrossCutting.Services.Asaas;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Interfaces;
using AgendaFotografo.WebApi.Services.Asaas;
using AgendaFotografo.WebApi.Services.Assinantes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AgendaFotografo.WebApi.Controllers;

/// <summary>
/// Avisos (webhook) do Asaas, tabela <c>ASAASEVENTOS</c> (plano 34). Anônimo, protegido pelo cabeçalho <c>asaas-access-token</c>. Só guarda o
/// aviso e acorda o processamento: <b>nunca consulta o Asaas na requisição</b> e não tem limite de requisições (poderia pausar a fila deles).
/// <para>
/// A action não tem parâmetros e o repositório não é injetado no construtor de propósito: sem parâmetros o MVC não lê o corpo, e a resposta a um
/// token errado sai sem ler o corpo nem tocar no banco. Nunca logar corpo, token, código do aviso ou do cliente.
/// </para>
/// </summary>
public class AsaasWebhookController(
    AsaasSettings settings,
    AsaasEventosSinal sinal,
    IServiceScopeFactory escopos,
    ILogger<AsaasWebhookController> logger) : AgendaFotografoController
{
    private const string CabecalhoToken = "asaas-access-token";
    private const int LimiteCorpo = 256 * 1024;

    /// <summary>O Asaas espera 10 s; depois deste prazo responde 503 e ele reenvia.</summary>
    private static readonly TimeSpan Prazo = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Uma gravação por vez (a API tem uma só instância): duas chegadas simultâneas do mesmo aviso não batem no índice único, e o EF não loga
    /// o código do aviso na mensagem de duplicidade.
    /// </summary>
    private static readonly SemaphoreSlim Gravacao = new(1, 1);

    private readonly AsaasSettings _settings = settings;
    private readonly AsaasEventosSinal _sinal = sinal;
    private readonly IServiceScopeFactory _escopos = escopos;
    private readonly ILogger<AsaasWebhookController> _logger = logger;

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Receber()
    {
        Response.Headers.CacheControl = "no-store";

        if (!_settings.WebhookLigado) return NotFound();
        if (!TokenConfere()) return Unauthorized();
        if (Request.ContentLength > LimiteCorpo) return StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
        prazo.CancelAfter(Prazo);
        try
        {
            using var corpo = new MemoryStream();
            var bloco = new byte[8192];
            int lidos;
            while ((lidos = await Request.Body.ReadAsync(bloco, prazo.Token)) > 0)
            {
                if (corpo.Length + lidos > LimiteCorpo) return StatusCode(StatusCodes.Status413PayloadTooLarge);
                corpo.Write(bloco, 0, lidos);
            }

            corpo.Position = 0;
            if (AsaasAvisoLeitura.Ler(corpo) is not { } aviso)
            {
                // 200 de propósito: um erro pausaria a fila do Asaas, e a conferência diária cobre a conta
                _logger.LogWarning("Aviso do Asaas ilegível ou sem código utilizável; descartado.");
                return Ok();
            }

            // WaitAsync garante o prazo mesmo se o banco demorar a atender o cancelamento; a gravação usa um escopo próprio
            await GravarAsync(aviso, prazo.Token).WaitAsync(prazo.Token);
            return Ok();
        }
        catch (Exception ex)
        {
            // Só o tipo do erro: a mensagem pode trazer dados do aviso
            _logger.LogError("Aviso do Asaas não gravado. Erro={Erro}", ex.GetType().Name);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>Um único cabeçalho, igual ao token configurado, comparado em tempo constante (pelos hashes, para o tamanho não vazar).</summary>
    private bool TokenConfere()
    {
        var valores = Request.Headers[CabecalhoToken];
        return valores.Count == 1 && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(valores[0] ?? string.Empty)),
            SHA256.HashData(Encoding.UTF8.GetBytes(_settings.WebhookToken)));
    }

    /// <summary>Grava o aviso novo e acorda o processamento. Código já gravado não grava de novo.</summary>
    private async Task GravarAsync(AsaasEvento aviso, CancellationToken cancellationToken)
    {
        await Gravacao.WaitAsync(cancellationToken);
        try
        {
            await using var escopo = _escopos.CreateAsyncScope();
            var repositorio = escopo.ServiceProvider.GetRequiredService<IBaseRepository<AsaasEvento>>();

            if (await repositorio.AnyAsync(x => x.AEV_CODIGO == aviso.AEV_CODIGO, cancellationToken)) return;

            try
            {
                await repositorio.InsertAsync(aviso, cancellationToken);
            }
            catch (DbUpdateException ex) when (AssinanteCadastro.EhDuplicidade(ex))
            {
                return;
            }

            _sinal.Acordar();
        }
        finally
        {
            Gravacao.Release();
        }
    }
}
