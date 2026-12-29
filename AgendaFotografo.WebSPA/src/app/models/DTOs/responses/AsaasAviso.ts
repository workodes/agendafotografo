/* eslint-disable @typescript-eslint/naming-convention */
import { SituacaoAviso } from 'app/models/enums/SituacaoAviso';

// Espelha AsaasAvisoItem (plano 37; GET Asaas/Avisos).
export interface AsaasAviso {
    RecebidoEm: string | null;
    /** Nome do evento do Asaas; pode vir vazio. */
    Tipo: string;
    /** Nulos quando a conta não é conhecida. */
    AssinanteId: string | null;
    AssinanteNome: string | null;
    Situacao: SituacaoAviso;
    ProximaTentativa: string | null;
}
