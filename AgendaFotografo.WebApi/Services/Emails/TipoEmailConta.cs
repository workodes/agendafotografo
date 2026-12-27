namespace AgendaFotografo.WebApi.Services.Emails;

/// <summary>Os e-mails da conta (planos 18 e 35). Interno: fora do contrato com o SPA.</summary>
public enum TipoEmailConta
{
    Confirmacao,
    BoasVindas,
    NovaSenha,
    DefinirSenha,
    TesteTerminando,
    PagamentoPendente,
    AcessoBloqueado
}
