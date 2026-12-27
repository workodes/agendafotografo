/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AssinarModel (plano 33; POST Assinatura/Assinar). Tudo opcional; o endereço é tudo ou nada.
// Telefone e endereço são só repassados ao Asaas: nunca gravar, colocar em URL ou logar.
export interface AssinarModel {
    /** Só dígitos; usado só se a conta não tiver documento. */
    ASS_CPF_CNPJ: string | null;
    /** Só dígitos (DDD + número); usado só se a conta não tiver telefone. */
    Telefone: string | null;
    /** 8 dígitos. */
    Cep: string | null;
    Endereco: string | null;
    Numero: string | null;
    Complemento: string | null;
    Bairro: string | null;
}
