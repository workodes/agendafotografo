// Espelha MotivoBloqueio do C# (plano 37).
export enum MotivoBloqueio {
    TesteVencido = 1,
    PagamentoEmAtraso = 2,
    PagamentoDesfeito = 3,
    AssinaturaCancelada = 4,
}

export const MOTIVO_BLOQUEIO_ROTULO: Record<number, string> = {
    [MotivoBloqueio.TesteVencido]: 'teste vencido',
    [MotivoBloqueio.PagamentoEmAtraso]: 'pagamento em atraso',
    [MotivoBloqueio.PagamentoDesfeito]: 'pagamento desfeito',
    [MotivoBloqueio.AssinaturaCancelada]: 'assinatura cancelada',
};
