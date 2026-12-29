namespace AgendaFotografo.WebApi.Models.Asaas;

/// <summary>Por que o aviso aparece na lista do Admin (plano 37). Valores fixos (número no JSON; manter sincronia com o front).</summary>
public enum SituacaoAviso
{
    /// <summary>Ainda não processado (inclusive esperando nova tentativa).</summary>
    Aguardando = 1,
    ClienteDesconhecido = 2,
    Pendencia = 3,

    /// <summary>As tentativas acabaram.</summary>
    Falhou = 4,
    SemCliente = 5
}
