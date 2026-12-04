/* eslint-disable @typescript-eslint/naming-convention */
// Item de GET Plano/Opcoes (plano 26): o combo de planos do Admin. Gratuito = true no plano Gratuito
// (a conta passa a ser Gratuito: role Fotografo, só vê a agenda da escala e exige CPF/CNPJ).
export class PlanoOpcao {
    Id: string;
    Nome: string;
    Gratuito: boolean;
}
