/* eslint-disable @typescript-eslint/naming-convention */
import { EventoResumo } from './EventoResumo';

// Candidato de um evento (api/Evento/Candidatos, AprovarCandidato e RecusarCandidato). Id = Id da candidatura.
// ECA_STATUS = enum StatusCandidatura. OutrosEventos = conflito de data e hora (só avisa).
export class EventoCandidatoItem {
    Id: string;
    MembroId: string;
    MEM_NOME: string;
    MEM_INSTAGRAM?: string | null;
    MEM_FUNCAO: number;
    MEM_ATIVO: boolean;
    ECA_STATUS: number;
    CandidatadoEm: string;
    Escalado: boolean;
    OutrosEventos: EventoResumo[];
}
