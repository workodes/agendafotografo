/* eslint-disable @typescript-eslint/naming-convention */
// PlanoModel da API (plano 24). Entrada: Id, PLA_NOME, PLA_VALOR, PLA_RECORRENCIA, PLA_MOSTRAR_LANDING, PLA_DESCRICAO, PLA_ORDEM,
// PLA_DESTAQUE e Modulos. Só saída (a API ignora na entrada): PLA_ATIVO, QtdAssinantes, PadraoAutocadastro e PlanoGratuito.
export class Plano {
    Id?: string | null;
    PLA_NOME: string;
    /** Valor em reais, só exibição (0 a 99.999.999,99). */
    PLA_VALOR: number;
    /** RecorrenciaPlano: 1 Mensal, 2 Anual. */
    PLA_RECORRENCIA: number;
    /** TipoPlano (plano 27): 1 Individual, 2 Organizador. Obrigatório; no Gratuito é sempre 1. */
    PLA_TIPO: number;
    PLA_MOSTRAR_LANDING: boolean;
    PLA_DESCRICAO?: string | null;
    PLA_ORDEM: number;
    PLA_DESTAQUE: boolean;
    /**
     * Módulos liberados (linha presente = liberado). Lista vazia é válida (só a base).
     * Plano 27: no Gratuito, marcado = aparece no menu da conta Gratuito com cadeado (não libera o uso; PLM_TEXTO_LANDING sempre null).
     */
    Modulos: PlanoModuloItem[];
    PLA_ATIVO?: boolean;
    QtdAssinantes?: number;
    /** Plano do autocadastro ("Organizador completo"): não pode ser excluído nem inativado e sempre aparece na vitrine (plano 26). */
    PadraoAutocadastro?: boolean;
    /** Plano 26: o plano Gratuito (não é excluído nem inativado, valor sempre 0, tipo sempre Individual). */
    PlanoGratuito?: boolean;
}

export class PlanoModuloItem {
    /** ModuloPlano. */
    PLM_MODULO: number;
    /** Texto do módulo no cartão da vitrine da landing (até 150; vazio = nome do módulo). */
    PLM_TEXTO_LANDING?: string | null;
}
