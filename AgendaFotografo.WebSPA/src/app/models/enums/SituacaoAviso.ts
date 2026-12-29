// Espelha SituacaoAviso do C# (plano 37): por que o aviso do Asaas aparece na lista do Admin.
export enum SituacaoAviso {
    Aguardando = 1,
    ClienteDesconhecido = 2,
    Pendencia = 3,
    Falhou = 4,
    SemCliente = 5,
}

export const SITUACAO_AVISO_ROTULO: Record<number, string> = {
    [SituacaoAviso.Aguardando]: 'Aguardando processamento',
    [SituacaoAviso.ClienteDesconhecido]: 'O cliente do Asaas não é de nenhuma conta do sistema',
    [SituacaoAviso.Pendencia]: 'Pendência na assinatura. Abra a conta e confira',
    [SituacaoAviso.Falhou]: 'Falhou: as tentativas acabaram',
    [SituacaoAviso.SemCliente]: 'O aviso veio sem cliente',
};
