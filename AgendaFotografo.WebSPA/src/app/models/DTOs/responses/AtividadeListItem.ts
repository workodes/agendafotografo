/* eslint-disable @typescript-eslint/naming-convention */
// api/Atividade/Listar (plano 29). Datas ISO sem fuso. TipoConta = TipoContaUso; UltimaAcaoTipo = TipoAtividade; Situacao = SituacaoUso (sempre null no Gratuito).
export class AtividadeListItem {
    Id: string;
    ASS_NOME: string;
    ASS_EMAIL: string;
    ASS_ATIVO: boolean;
    TipoConta: number;
    PlanoNome?: string | null;
    CadastradoEm?: string | null;
    UltimaAcaoEm?: string | null;
    UltimaAcaoTipo?: number | null;
    Acoes30Dias: number;
    DiasComAcao30: number;
    Situacao?: number | null;
}
