/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.WebApi/Models/Atividade/TipoContaUso.cs (plano 29, só resposta). Os valores numéricos fazem parte do contrato com a API.
export enum TipoContaUso {
    Coordenador = 1,
    FotografoPago = 2,
    Gratuito = 3,
}

export const TIPO_CONTA_USO_ROTULO: Record<number, string> = {
    [TipoContaUso.Coordenador]: 'Coordenador',
    [TipoContaUso.FotografoPago]: 'Fotógrafo pago',
    [TipoContaUso.Gratuito]: 'Gratuito',
};

// Opções do filtro de tipo da lista.
export const TIPO_CONTA_USO = [
    { valor: TipoContaUso.Coordenador, rotulo: TIPO_CONTA_USO_ROTULO[TipoContaUso.Coordenador] },
    { valor: TipoContaUso.FotografoPago, rotulo: TIPO_CONTA_USO_ROTULO[TipoContaUso.FotografoPago] },
    { valor: TipoContaUso.Gratuito, rotulo: TIPO_CONTA_USO_ROTULO[TipoContaUso.Gratuito] },
];

// Classes (Tailwind) do chip de tipo, escritas por extenso para o Tailwind enxergar.
export const TIPO_CONTA_USO_COR: Record<number, string> = {
    [TipoContaUso.Coordenador]: 'bg-accent-100 text-accent-800',
    [TipoContaUso.FotografoPago]: 'bg-primary-100 text-primary-800',
    [TipoContaUso.Gratuito]: 'bg-gray-200 text-gray-800',
};
