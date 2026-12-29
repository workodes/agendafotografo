// Espelha AcessoPagamento do C# (plano 37). Nulo no JSON = a conta não seria bloqueada.
export enum AcessoPagamento {
    Bloqueado = 1,
    /** O bloqueio está desligado: a conta será bloqueada quando for ligado. */
    SeraBloqueado = 2,
}
