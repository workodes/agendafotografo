/* eslint-disable @typescript-eslint/naming-convention */
// Vaga aberta para o candidato (api/Vaga/Listar). Datas "yyyy-MM-dd", hora "HH:mm:ss" ou null.
// MinhaCandidatura = enum StatusCandidatura (null = ainda não se candidatou).
export class VagaItem {
    EventoId: string;
    EVE_NOME: string;
    EVE_DATA: string;
    EVE_HORA?: string | null;
    EVE_CIDADE: string;
    EVE_LOCAL?: string | null;
    TipoEventoNome: string;
    CoordenadorNome: string;
    EVE_CANDIDATURA_PRAZO?: string | null;
    EVE_CANDIDATURA_VAGAS?: number | null;
    MinhaCandidatura?: number | null;
    Escalado: boolean;
}

// Detalhe (api/Vaga/Obter): lista branca; o flyer vem por api/Vaga/Arquivo.
export class VagaEventoModel extends VagaItem {
    EVE_INFORMACOES?: string | null;
    TemFlyer: boolean;
}
