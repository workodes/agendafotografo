// Espelha FiltroPagamento do C# (plano 37; parâmetro `pagamento` do Assinante/Listar).
export enum FiltroPagamento {
    EmAtraso = 1,
    /** Bloqueadas por pagamento ou, com o bloqueio desligado, as que serão. */
    Bloqueadas = 2,
    SemPrazo = 3,
    ComPendencia = 4,
}
