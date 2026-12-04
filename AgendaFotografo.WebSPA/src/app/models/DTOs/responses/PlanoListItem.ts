/* eslint-disable @typescript-eslint/naming-convention */
// Linha de GET Plano/Listar (plano 24).
export class PlanoListItem {
    Id: string;
    PLA_NOME: string;
    PLA_VALOR: number;
    /** RecorrenciaPlano: 1 Mensal, 2 Anual. */
    PLA_RECORRENCIA: number;
    /** TipoPlano (plano 27): 1 Individual, 2 Organizador. */
    PLA_TIPO: number;
    PLA_ATIVO: boolean;
    PLA_MOSTRAR_LANDING: boolean;
    PLA_ORDEM: number;
    QtdModulos: number;
    QtdAssinantes: number;
    PadraoAutocadastro: boolean;
    /** Plano 26: o plano Gratuito (não é excluído nem inativado, valor sempre 0, tipo Individual; QtdModulos = módulos marcados para o menu com cadeado). */
    PlanoGratuito: boolean;
}
