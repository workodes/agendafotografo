namespace AgendaFotografo.WebApi.Models.Assinantes;

/// <summary>Bloqueio por pagamento visto pelo Admin (plano 37). Nulo no JSON = a conta não seria bloqueada.</summary>
public enum AcessoPagamento
{
    Bloqueado = 1,

    /// <summary>O bloqueio está desligado: a conta será bloqueada quando for ligado.</summary>
    SeraBloqueado = 2
}
