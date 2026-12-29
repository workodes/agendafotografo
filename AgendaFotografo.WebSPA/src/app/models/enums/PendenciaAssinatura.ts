// Espelha PendenciaAssinatura do C# (plano 37): o que o sistema não resolve sozinho no Asaas.
export enum PendenciaAssinatura {
    DuasAssinaturas = 1,
    NaoEncontrada = 2,
    Inativa = 3,
    SemCobrancas = 4,
    Desconhecida = 5,
}

export const PENDENCIA_ASSINATURA_ROTULO: Record<number, string> = {
    [PendenciaAssinatura.DuasAssinaturas]: 'Duas assinaturas no Asaas',
    [PendenciaAssinatura.NaoEncontrada]: 'Assinatura não encontrada no Asaas',
    [PendenciaAssinatura.Inativa]: 'Assinatura inativa no Asaas',
    [PendenciaAssinatura.SemCobrancas]: 'Assinatura sem cobranças no Asaas',
    [PendenciaAssinatura.Desconhecida]: 'Situação desconhecida no Asaas',
};
