/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.Domain/Enums/TipoPlano.cs (plano 27). Os valores numéricos fazem parte do contrato com a API.
// O 0 não é membro: é só o valor de transição da migration (a API recusa 0 com "Tipo do plano inválido").
export enum TipoPlano {
    Individual = 1,
    Organizador = 2,
}

export const TIPO_PLANO_ROTULO: Record<number, string> = {
    [TipoPlano.Individual]: 'Individual',
    [TipoPlano.Organizador]: 'Organizador',
};

export const TIPO_PLANO: { valor: number; rotulo: string }[] = [TipoPlano.Individual, TipoPlano.Organizador]
    .map(valor => ({ valor, rotulo: TIPO_PLANO_ROTULO[valor] }));
