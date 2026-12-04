/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.Domain/Enums/StatusCandidatura.cs (plano 25). Os valores numéricos fazem parte do contrato com a API.
export enum StatusCandidatura {
    Aguardando = 1,
    Aprovada = 2,
    Recusada = 3,
}

// Rótulos para o coordenador (lista de candidatos da ficha do evento).
export const STATUS_CANDIDATURA_ROTULO: Record<number, string> = {
    [StatusCandidatura.Aguardando]: 'Aguardando',
    [StatusCandidatura.Aprovada]: 'Aprovada',
    [StatusCandidatura.Recusada]: 'Recusada',
};

// Rótulos para o candidato (aba Vagas).
export const STATUS_CANDIDATURA_ROTULO_CANDIDATO: Record<number, string> = {
    [StatusCandidatura.Aguardando]: 'Aguardando o coordenador',
    [StatusCandidatura.Aprovada]: 'Aprovado',
    [StatusCandidatura.Recusada]: 'Não selecionado',
};

// Classes (Tailwind) do chip. Escritas por extenso para o Tailwind enxergar.
export const STATUS_CANDIDATURA_COR: Record<number, string> = {
    [StatusCandidatura.Aguardando]: 'bg-amber-100 text-amber-800',
    [StatusCandidatura.Aprovada]: 'bg-green-100 text-green-800',
    [StatusCandidatura.Recusada]: 'bg-gray-200 text-gray-700',
};
