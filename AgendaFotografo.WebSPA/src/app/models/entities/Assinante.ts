/* eslint-disable @typescript-eslint/naming-convention */
import { AcessoPagamento } from 'app/models/enums/AcessoPagamento';
import { MotivoBloqueio } from 'app/models/enums/MotivoBloqueio';
import { PendenciaAssinatura } from 'app/models/enums/PendenciaAssinatura';
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';

// AssinanteModel da API. Entrada: Id, ASS_NOME, ASS_CPF_CNPJ, ASS_EMAIL, ASS_TELEFONE, ASS_TESTE_ATE (e ASS_PLANO_ID só no Criar
// e DocumentoAoAbrir só no Atualizar).
// Só saída: ASS_ATIVO, ExigirTrocaSenha, LastLogin, CreatedAt (a API ignora na entrada).
export class Assinante {
    Id?: string;
    ASS_NOME: string;
    ASS_CPF_CNPJ?: string | null;
    ASS_EMAIL: string;
    ASS_TELEFONE?: string | null;
    ASS_ATIVO?: boolean;
    ExigirTrocaSenha?: boolean;
    LastLogin?: string | null;
    CreatedAt?: string;
    /** Entrada e saída: "yyyy-MM-dd" ou null (sem prazo). */
    ASS_TESTE_ATE?: string | null;
    /** Só saída (TipoAssinante, plano 24: 1 = com plano, 2 = Gratuito). */
    ASS_TIPO?: number;
    /**
     * Plano 24. Entrada só no Criar (null = plano do autocadastro; o Gratuito é recusado); o Atualizar ignora (a troca é pelo AlterarPlano).
     * Na saída, o Gratuito vem com o Id do plano Gratuito (plano 26); a conta Gratuito é identificada por ASS_TIPO = 2.
     */
    ASS_PLANO_ID?: string | null;
    /** Só saída: nome do plano (também no Gratuito, plano 26). */
    PlanoNome?: string | null;
    /** Só saída (OrigemAssinante). */
    ASS_ORIGEM?: number;
    /** Só saída: null = sem prazo, 0 = encerrado. */
    TesteDiasRestantes?: number | null;
    /** Plano 34, só saída (Listar e Obter): null = nunca assinou. */
    AssinaturaStatus?: StatusAssinatura | null;
    /** Só com assinatura Ativa ou Atrasada. */
    AssinaturaPagamento?: SituacaoPagamento | null;
    /** "AAAA-MM-DD" ou null. */
    AssinaturaPagoAte?: string | null;
    /** "AAAA-MM-DD" ou null. */
    AssinaturaPrimeiraCobranca?: string | null;
    /** Plano 37, só saída: null = a conta não seria bloqueada por pagamento. */
    AcessoPagamento?: AcessoPagamento | null;
    /** Só vem junto com o AcessoPagamento. */
    AcessoMotivo?: MotivoBloqueio | null;
    /** Plano 37, só saída. */
    AssinaturaPendencia?: PendenciaAssinatura | null;
    /** Plano 37, só na ficha: última conferência no Asaas que deu certo. */
    AssinaturaConferidaEm?: string | null;
    /** Só saída, só no Atualizar (plano 32): a ficha foi salva, mas o Asaas não foi atualizado. */
    AvisoAsaas?: string | null;
    /** Só entrada, só no Atualizar (plano 32): o ASS_CPF_CNPJ que a API devolveu à ficha (null = sem documento). */
    DocumentoAoAbrir?: string | null;
}
