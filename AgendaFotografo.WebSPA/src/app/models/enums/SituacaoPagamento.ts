// Espelha SituacaoPagamento do C# (plano 34). A API só manda com assinatura Ativa ou Atrasada; senão, nulo.
export enum SituacaoPagamento {
    Agendado = 1,
    Confirmado = 2,
    EmConfirmacao = 3,
    EmAtraso = 4,
}
