/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.WebApi/Models/Asaas/SituacaoAsaas.cs (plano 31, só resposta). Os valores numéricos fazem parte do contrato com a API.
export enum SituacaoAsaas {
    Desligado = 1,
    Conectado = 2,
    ConfiguracaoInvalida = 3,
    ChaveRecusada = 4,
    AcessoNegado = 5,
    LimiteAtingido = 6,
    SemResposta = 7,
}

export const SITUACAO_ASAAS_ROTULO: Record<number, string> = {
    [SituacaoAsaas.Desligado]: 'Desligado',
    [SituacaoAsaas.Conectado]: 'Conectado',
    [SituacaoAsaas.ConfiguracaoInvalida]: 'Configuração inválida',
    [SituacaoAsaas.ChaveRecusada]: 'Chave recusada',
    [SituacaoAsaas.AcessoNegado]: 'Acesso negado',
    [SituacaoAsaas.LimiteAtingido]: 'Limite atingido',
    [SituacaoAsaas.SemResposta]: 'Sem resposta',
};

// Classes (Tailwind) do selo, escritas por extenso para o Tailwind enxergar. O selo sempre leva o texto (nunca só cor).
export const SITUACAO_ASAAS_COR: Record<number, string> = {
    [SituacaoAsaas.Desligado]: 'bg-stone-200 text-stone-700',
    [SituacaoAsaas.Conectado]: 'bg-green-100 text-green-800',
    [SituacaoAsaas.ConfiguracaoInvalida]: 'bg-red-100 text-red-800',
    [SituacaoAsaas.ChaveRecusada]: 'bg-red-100 text-red-800',
    [SituacaoAsaas.AcessoNegado]: 'bg-red-100 text-red-800',
    [SituacaoAsaas.LimiteAtingido]: 'bg-amber-100 text-amber-800',
    [SituacaoAsaas.SemResposta]: 'bg-amber-100 text-amber-800',
};
