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
    /** Plano 36: já teve assinatura e não há vigente (pode vir com `Status` Aguardando, de quem começou a assinar de novo). */
    Cancelada?: boolean;
    /** "AAAA-MM-DD" ou null: maior data entre o teste e o "pago até", se for de hoje em diante. */
    UsaAte?: string | null;
    /** "AAAA-MM-DD" ou null: só com a assinatura em dia. */
    ProximaCobranca?: string | null;
    /** Continua verdadeiro com a troca aberta ("Abrir de novo"). */
    PodeTrocarCartao?: boolean;
    /** Atrasada sem o primeiro pagamento estornado; falso numa Atrasada = o pagamento foi desfeito. */
    PodePagarFatura?: boolean;
    TrocaEmAndamento?: boolean;
    /** "Voltar a assinar": a assinatura nova (numa vigente, os campos de cima são os contratados). Só com Atrasada em plano que pode ser
     * assinado; sem `PrecoAtual`, a volta não é oferecida. */
    PlanoAtualNome?: string | null;
    PrecoAtual?: number | null;
    /** "AAAA-MM-DD" ou null. */
    PrimeiraCobrancaAoVoltar?: string | null;
    CobrancaHojeAoVoltar?: boolean;
}
