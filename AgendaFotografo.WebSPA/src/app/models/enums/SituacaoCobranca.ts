// Espelha o enum SituacaoCobranca da API (plano 36): situação de cada cobrança no histórico.
export enum SituacaoCobranca {
    Paga = 1,
    AVencer = 2,
    Vencida = 3,
    Estornada = 4,
    Contestada = 5,
    EmAnalise = 6,
}
