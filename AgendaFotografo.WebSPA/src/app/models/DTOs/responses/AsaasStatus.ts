/* eslint-disable @typescript-eslint/naming-convention */
import { AmbienteAsaas } from 'app/models/enums/AmbienteAsaas';
import { SituacaoAsaas } from 'app/models/enums/SituacaoAsaas';

// Espelha AsaasStatusResponse (plano 31; GET Asaas/Status).
export interface AsaasStatus {
    Situacao: SituacaoAsaas;
    /** Nulo quando o pagamento está desligado ou a configuração é inválida. */
    Ambiente: AmbienteAsaas | null;
    /** Texto pronto para a tela. */
    Mensagem: string;
}
