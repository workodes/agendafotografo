// Filtros de api/Atividade/Listar (plano 29). tipo = TipoContaUso (1 a 3); situacao = SituacaoUso (1 a 3; com ela o Gratuito não aparece);
// ativo: 'true' (padrão), 'false' ou 'todos'. busca só por nome e e-mail.
export interface AtividadeFiltro {
    page: number;
    pageSize: number;
    busca?: string | null;
    tipo?: number | null;
    situacao?: number | null;
    ativo?: string | null;
}
