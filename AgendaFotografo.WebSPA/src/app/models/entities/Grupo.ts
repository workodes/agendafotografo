/* eslint-disable @typescript-eslint/naming-convention */
// GrupoModel da API. Na entrada só Id, GRU_NOME e MembroIds são lidos; GRU_ATIVO e Membros só vêm na saída
// (o status muda por Inativar/Ativar).
export class GrupoMembroItem {
    Id: string;
    MEM_NOME: string;
    MEM_INSTAGRAM?: string | null;
    MEM_FUNCAO: number;
    MEM_ATIVO: boolean;
}

export class Grupo {
    Id?: string;
    GRU_NOME: string;
    GRU_ATIVO?: boolean;
    MembroIds: string[];
    Membros?: GrupoMembroItem[];
}
