/* eslint-disable @typescript-eslint/naming-convention */
// Espelha SituacaoAssinaturaResponse (plano 32; GET Assinatura/Situacao).
export interface SituacaoAssinatura {
    Disponivel: boolean;
    /** Motivo, quando não disponível. */
    Mensagem: string | null;
    PlanoNome: string | null;
    PlanoValor: number;
    /** Conta sem CPF/CNPJ. */
    PrecisaDocumento: boolean;
}
