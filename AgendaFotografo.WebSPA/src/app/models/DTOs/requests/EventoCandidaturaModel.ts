/* eslint-disable @typescript-eslint/naming-convention */
// Corpo de api/Evento/AtualizarCandidatura. Prazo "yyyy-MM-dd" ou null; vagas de 1 a 99 ou null.
export class EventoCandidaturaModel {
    EVE_CANDIDATURA_ABERTA: boolean;
    EVE_CANDIDATURA_SO_GRUPOS: boolean;
    EVE_CANDIDATURA_PRAZO: string | null;
    EVE_CANDIDATURA_VAGAS: number | null;
    GrupoIds: string[];
}

// Corpo opcional de api/Evento/AprovarCandidato.
export class EventoCandidatoAprovarModel {
    EVM_POSICAO?: string | null;
}
