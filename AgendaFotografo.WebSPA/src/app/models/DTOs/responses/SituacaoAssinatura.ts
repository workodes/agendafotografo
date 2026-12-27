/* eslint-disable @typescript-eslint/naming-convention */
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';

// Espelha SituacaoAssinaturaResponse (planos 32 a 34; GET Assinatura/Situacao e POST Assinatura/Conferir).
export interface SituacaoAssinatura {
    Disponivel: boolean;
    /** Motivo, quando não disponível. */
    Mensagem: string | null;
    /** Do plano atual; com assinatura Ativa, o contratado. */
    PlanoNome: string | null;
    PlanoValor: number;
    /** Conta sem CPF/CNPJ. */
    PrecisaDocumento: boolean;
    /** Conta sem telefone utilizável. O número nunca vem na resposta. */
    PrecisaTelefone: boolean;
    /** Falso só quando há um pagamento aberto que pode ser reaproveitado. */
    PrecisaEndereco: boolean;
    /** null = nunca assinou. */
    Status: StatusAssinatura | null;
    /** "AAAA-MM-DD" (data sem hora: nunca usar new Date(texto)). */
    PrimeiraCobranca: string | null;
    /** A primeira cobrança é hoje pelo relógio da API (Brasília); não comparar com a data do aparelho. */
    CobrancaHoje: boolean;
    /** Plano 34: null sem assinatura Ativa ou Atrasada. */
    Pagamento: SituacaoPagamento | null;
    /** "AAAA-MM-DD" ou null. */
    PagoAte: string | null;
    /** Plano 35: a conta está bloqueada por falta de pagamento. */
    AcessoBloqueado?: boolean;
}
