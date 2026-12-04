/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.Domain/Enums/StatusEvento.cs. Os valores numéricos fazem parte do contrato com a API.
export enum StatusEvento {
    Pendente = 1,
    Confirmado = 2,
    Realizado = 3,
    Cancelado = 4,
}

export const STATUS_EVENTO_ROTULO: Record<number, string> = {
    [StatusEvento.Pendente]: 'Pendente',
    [StatusEvento.Confirmado]: 'Confirmado',
    [StatusEvento.Realizado]: 'Realizado',
    [StatusEvento.Cancelado]: 'Cancelado',
};

// Classes (Tailwind) do chip de status. Escritas por extenso para o Tailwind enxergar.
export const STATUS_EVENTO_COR: Record<number, string> = {
    [StatusEvento.Pendente]: 'bg-amber-100 text-amber-800',
    [StatusEvento.Confirmado]: 'bg-green-100 text-green-800',
    [StatusEvento.Realizado]: 'bg-blue-100 text-blue-800',
    [StatusEvento.Cancelado]: 'bg-gray-200 text-gray-600',
};

// Lista para o select de status (ficha e filtro).
export const STATUS_EVENTO: { valor: number; rotulo: string }[] = [
    StatusEvento.Pendente, StatusEvento.Confirmado, StatusEvento.Realizado, StatusEvento.Cancelado,
].map(valor => ({ valor, rotulo: STATUS_EVENTO_ROTULO[valor] }));

// Cor sólida do marcador de status no calendário (celular). Escritas por extenso para o Tailwind enxergar.
export const STATUS_EVENTO_PONTO: Record<number, string> = {
    [StatusEvento.Pendente]: 'bg-amber-500',
    [StatusEvento.Confirmado]: 'bg-green-500',
    [StatusEvento.Realizado]: 'bg-blue-500',
    [StatusEvento.Cancelado]: 'bg-gray-400',
};

// Ordem de exibição dentro do dia (Agenda, Visão do dia e menu do status). Espelha AgendaConsulta.OrdemStatus da API.
export const STATUS_EVENTO_ORDEM: number[] = [
    StatusEvento.Confirmado, StatusEvento.Pendente, StatusEvento.Realizado, StatusEvento.Cancelado,
];

/** Posição do status na ordem de exibição (0 = primeiro). */
export function posicaoStatusEvento(status: number): number {
    const i = STATUS_EVENTO_ORDEM.indexOf(status);
    return i < 0 ? STATUS_EVENTO_ORDEM.length : i;
}
