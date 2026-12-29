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
    /** Plano 37. */
    AvisosLigados: boolean;
    /** Plano 37: o que vale de fato (sem o pagamento configurado vem false). */
    BloqueioLigado: boolean;
    /** Plano 37: quando chegou o último aviso; null = nenhum. */
    UltimoAvisoEm: string | null;
}
