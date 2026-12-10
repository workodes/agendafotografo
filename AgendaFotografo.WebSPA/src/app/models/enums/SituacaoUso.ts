/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.WebApi/Models/Atividade/SituacaoUso.cs (plano 29, só resposta). Os valores numéricos fazem parte do contrato com a API.
// Usando = última ação há até 7 dias; Esfriando = de 8 a 30; Parado = mais de 30 ou sem ação. A conta Gratuito vem sem situação (null).
export enum SituacaoUso {
    Usando = 1,
    Esfriando = 2,
    Parado = 3,
}

export const SITUACAO_USO_ROTULO: Record<number, string> = {
    [SituacaoUso.Usando]: 'Usando',
    [SituacaoUso.Esfriando]: 'Esfriando',
    [SituacaoUso.Parado]: 'Parado',
};

// Classes (Tailwind) do selo, escritas por extenso para o Tailwind enxergar. O selo sempre leva o texto (nunca só cor).
export const SITUACAO_USO_COR: Record<number, string> = {
    [SituacaoUso.Usando]: 'bg-green-100 text-green-800',
    [SituacaoUso.Esfriando]: 'bg-amber-100 text-amber-800',
    [SituacaoUso.Parado]: 'bg-stone-200 text-stone-700',
};

// Opções do filtro de situação da lista.
export const SITUACAO_USO = [
    { valor: SituacaoUso.Usando, rotulo: SITUACAO_USO_ROTULO[SituacaoUso.Usando] },
    { valor: SituacaoUso.Esfriando, rotulo: SITUACAO_USO_ROTULO[SituacaoUso.Esfriando] },
    { valor: SituacaoUso.Parado, rotulo: SITUACAO_USO_ROTULO[SituacaoUso.Parado] },
];
