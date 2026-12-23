/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.CrossCutting/Services/Asaas/AmbienteAsaas.cs (plano 31, só resposta).
export enum AmbienteAsaas {
    Sandbox = 1,
    Producao = 2,
}

export const AMBIENTE_ASAAS_ROTULO: Record<number, string> = {
    [AmbienteAsaas.Sandbox]: 'Sandbox',
    [AmbienteAsaas.Producao]: 'Produção',
};
