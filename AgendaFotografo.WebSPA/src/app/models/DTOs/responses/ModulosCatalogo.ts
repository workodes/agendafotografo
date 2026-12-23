/* eslint-disable @typescript-eslint/naming-convention */
// GET Plano/Modulos (plano 24): catálogo montado pela API a partir do enum ModuloPlano (módulo novo aparece sozinho).
export class ModulosCatalogo {
    Liberaveis: ModuloCatalogoItem[];
    /** O que todo plano tem, sem caixa na tela (só texto). */
    SempreLiberados: string[];
    /** Plano 30: o que todo plano Individual tem (sem Equipe, Organizadores e Tipos de evento). */
    SempreLiberadosIndividual: string[];
}

export class ModuloCatalogoItem {
    /** ModuloPlano. */
    Modulo: number;
    Nome: string;
    Descricao: string;
    /** Plano 30: módulo só do plano Organizador (Visão da semana e Candidaturas); some da ficha do plano Individual, inclusive do Gratuito. */
    SoOrganizador: boolean;
}
