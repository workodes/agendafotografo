/* eslint-disable @typescript-eslint/naming-convention */
// api/Atividade/Resumo (plano 29). Só contas ativas. Com7Dias = Usando; Com30Dias = Usando + Esfriando; Paradas = Parado.
export class AtividadeResumoTipo {
    Total: number;
    Com7Dias: number;
    Com30Dias: number;
    Paradas: number;
}

// Gratuitos: Com30Dias = candidataram-se nos últimos 30 dias (não há selo de uso para eles).
export class AtividadeResumoGratuito {
    Total: number;
    Com30Dias: number;
}

// Contas distintas com ação na semana (segunda a domingo), por tipo de conta.
export class AtividadeSemana {
    /** "yyyy-MM-dd" (segunda-feira). */
    Inicio: string;
    Coordenadores: number;
    FotografosPagos: number;
    Gratuitos: number;
}

export class AtividadeResumo {
    /** "yyyy-MM-dd" (dia da API). */
    Hoje: string;
    Coordenadores: AtividadeResumoTipo;
    FotografosPagos: AtividadeResumoTipo;
    Gratuitos: AtividadeResumoGratuito;
    /** 8 semanas, da mais antiga à atual. */
    Semanas: AtividadeSemana[];
}
