/* eslint-disable @typescript-eslint/naming-convention */
import { SituacaoCobranca } from 'app/models/enums/SituacaoCobranca';

// Item de GET Assinatura/Historico (plano 36): a mais nova primeiro, até 24.
export interface CobrancaHistoricoItem {
    /** "AAAA-MM-DD". */
    Vencimento: string;
    Valor: number;
    Situacao: SituacaoCobranca;
}
