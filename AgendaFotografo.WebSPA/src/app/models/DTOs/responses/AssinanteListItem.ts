/* eslint-disable @typescript-eslint/naming-convention */
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';

export class AssinanteListItem {
    Id: string;
    ASS_NOME: string;
    ASS_EMAIL: string;
    ASS_TELEFONE?: string | null;
    ASS_CPF_CNPJ?: string | null;
    ASS_ATIVO: boolean;
    ExigirTrocaSenha: boolean;
    LastLogin?: string | null;
    ASS_TESTE_ATE?: string | null;
    ASS_ORIGEM: number;
    /** TipoAssinante (plano 24): 1 = com plano, 2 = Gratuito. */
    ASS_TIPO: number;
    /** Plano 24; no Gratuito, o Id do plano Gratuito (plano 26). Gratuito = ASS_TIPO 2. */
    ASS_PLANO_ID?: string | null;
    /** Plano 24: nome do plano (também no Gratuito, plano 26). */
    PlanoNome?: string | null;
    TesteDiasRestantes?: number | null;
    /** Plano 34, só saída (Listar e Obter): null = nunca assinou. */
    AssinaturaStatus?: StatusAssinatura | null;
    /** Só com assinatura Ativa ou Atrasada. */
    AssinaturaPagamento?: SituacaoPagamento | null;
    /** "AAAA-MM-DD" ou null. */
    AssinaturaPagoAte?: string | null;
    /** "AAAA-MM-DD" ou null. */
    AssinaturaPrimeiraCobranca?: string | null;
}
