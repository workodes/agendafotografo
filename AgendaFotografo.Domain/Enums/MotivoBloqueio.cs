namespace AgendaFotografo.Domain.Enums;

/// <summary>Por que a conta está (ou seria) bloqueada (plano 37). Valores fixos (número no JSON; manter sincronia com o front).</summary>
public enum MotivoBloqueio
{
    TesteVencido = 1,
    PagamentoEmAtraso = 2,
    PagamentoDesfeito = 3,
    AssinaturaCancelada = 4
}
