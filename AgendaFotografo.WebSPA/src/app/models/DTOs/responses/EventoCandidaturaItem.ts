/* eslint-disable @typescript-eslint/naming-convention */
// Saída de api/Evento/Candidatura e AtualizarCandidatura (plano 25).
export class EventoCandidaturaItem {
    EVE_CANDIDATURA_ABERTA: boolean;
    EVE_CANDIDATURA_SO_GRUPOS: boolean;
    EVE_CANDIDATURA_PRAZO?: string | null;
    EVE_CANDIDATURA_VAGAS?: number | null;
    GrupoIds: string[];
    Aguardando: number;
    Aprovadas: number;
    Recusadas: number;
}
