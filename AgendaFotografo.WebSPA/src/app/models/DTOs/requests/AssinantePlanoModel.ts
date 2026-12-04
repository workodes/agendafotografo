/* eslint-disable @typescript-eslint/naming-convention */
// Body de PUT Assinante/AlterarPlano (planos 24 e 26). ASS_PLANO_ID é obrigatório; o plano Gratuito deixa a conta como Gratuito
// (exige o CPF/CNPJ gravado). O antigo campo Gratuito saiu no plano 26.
export interface AssinantePlanoModel {
    Id: string;
    ASS_PLANO_ID: string;
}
