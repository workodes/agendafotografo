// Regras puras da tela "Minha assinatura" (plano 33).
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { formatarData } from './data-evento';

export type EstadoAssinatura = 'indisponivel' | 'nova' | 'aguardando' | 'ativa' | 'atrasada';

/** Sem assinatura e Cancelada caem em "nova" (dá para assinar de novo). */
export function estadoAssinatura(s: SituacaoAssinatura): EstadoAssinatura {
    if (!s.Disponivel) {
        return 'indisponivel';
    }
    switch (s.Status) {
        case StatusAssinatura.Ativa: return 'ativa';
        case StatusAssinatura.Atrasada: return 'atrasada';
        case StatusAssinatura.Aguardando: return 'aguardando';
        default: return 'nova';
    }
}

/** Quando é a primeira cobrança, em uma frase. `hoje` vem da API (`CobrancaHoje`): o aparelho pode estar em outro dia. */
export function avisoPrimeiraCobranca(data: string | null, hoje: boolean): string {
    const formatada = formatarData(data);
    if (!formatada) {
        return '';
    }
    return hoje
        ? 'A primeira cobrança é hoje.'
        : `Hoje nada é cobrado. A primeira cobrança será em ${formatada}.`;
}

/**
 * Endereço que pode ser aberto: https, host asaas.com ou terminado em .asaas.com, sem usuário nem porta. Senão, null.
 * Abrir sempre o valor devolvido (o que foi de fato conferido), nunca o texto original.
 */
export function linkPagamentoSeguro(link: string | null | undefined): string | null {
    if (!link || !/^https:\/\//i.test(link) || /[\s\\]/.test(link)) {
        return null;
    }
    try {
        const url = new URL(link);
        const host = url.hostname;
        const doAsaas = host === 'asaas.com' || host.endsWith('.asaas.com');
        return url.protocol === 'https:' && doAsaas && !url.username && !url.password && !url.port ? url.href : null;
    } catch {
        return null;
    }
}

/** A assinatura precisa do suporte: insistir não resolve. Textos exatos da API (`Assinaturas.MsgPendencia` e `MsgJaTemAssinatura`). */
export function precisaSuporte(texto: string): boolean {
    return texto === 'Encontramos uma pendência na sua assinatura. Fale com o suporte.' || texto === 'Sua conta já tem uma assinatura.';
}

/** Texto da API (400, 403 e 429; uma mensagem por linha). Nos demais erros (rede, proxy), a mensagem padrão. */
export function textoErroAssinatura(error: any, padrao: string): string {
    const texto = error?.error;
    if ([400, 403, 429].includes(error?.status) && typeof texto === 'string' && texto.trim()) {
        return texto.split('\n').map(l => l.trim()).filter(l => l).join('\n');
    }
    return padrao;
}
