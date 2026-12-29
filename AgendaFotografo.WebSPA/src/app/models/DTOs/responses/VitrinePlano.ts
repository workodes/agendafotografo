/* eslint-disable @typescript-eslint/naming-convention */
// Item de GET Plano/Vitrine (anônimo, plano 26): os planos ativos e "Mostrar na landing", na ordem da API.
// Espelha PlanoVitrineItem.cs (lista branca); nomes C# exatos.
export class VitrinePlano {
    Id: string;
    PLA_NOME: string;
    PLA_DESCRICAO: string | null;
    /** Valor em reais (0 = "Grátis"); só exibição, sem cobrança. */
    PLA_VALOR: number;
    /** RecorrenciaPlano: 1 Mensal, 2 Anual. */
    PLA_RECORRENCIA: number;
    PLA_DESTAQUE: boolean;
    /** Plano Gratuito: conta de fotógrafo grátis (role Fotografo), sem teste e com CPF/CNPJ obrigatório. */
    Gratuito: boolean;
    /** Plano do autocadastro: vale quando o /sign-up não traz plano (ou traz um fora da vitrine). */
    Padrao: boolean;
    /** Dias do teste grátis quando o plano tem teste (valor maior que 0 e não Gratuito); senão null. */
    DiasGratis: number | null;
    /** Linhas do cartão, já na ordem. */
    Itens: string[];
    /** Só em `UpgradePlano/Planos` (plano 37): a conta entraria bloqueada neste plano até pagar. Ausente = false. */
    BloqueadoAtePagar?: boolean;
}
