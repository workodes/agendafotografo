/* eslint-disable @typescript-eslint/naming-convention */
// Espelha PrepararClienteModel (plano 32; POST Assinatura/PrepararCliente).
export interface PrepararClienteModel {
    /** Só dígitos. Usado apenas se a conta não tiver documento; senão vai nulo. */
    ASS_CPF_CNPJ: string | null;
}
