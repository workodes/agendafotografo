// Regras puras da assinatura: tela "Minha assinatura" (planos 33 e 34) e selo do Admin (plano 34).
import { SUPORTE_WHATSAPP } from 'app/core/constants/Contato';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { SituacaoCobranca } from 'app/models/enums/SituacaoCobranca';
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { formatarData, hojeIso } from './data-evento';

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

export interface ResumoPagamento {
    titulo: string;
    textos: string[];
    icone: string;
    cor: string;
    /** A tela acrescenta "Fale com o suporte" com o link do WhatsApp. */
    suporte?: boolean;
}

/** O que a tela mostra com assinatura Ativa ou Atrasada. */
export function resumoPagamento(s: SituacaoAssinatura): ResumoPagamento {
    const pagoAte = formatarData(s.PagoAte);
    const primeira = formatarData(s.PrimeiraCobranca);
    const proxima = formatarData(s.ProximaCobranca);
    const certo = { icone: 'heroicons_outline:check-circle', cor: 'text-green-700' };
    // A linha Atrasada manda mesmo que o Pagamento não venha.
    const pagamento = s.Status === StatusAssinatura.Atrasada ? SituacaoPagamento.EmAtraso : s.Pagamento;
    switch (pagamento) {
        case SituacaoPagamento.EmAtraso: {
            const atraso = { icone: 'heroicons_outline:exclamation-triangle', cor: 'text-red-700' };
            // Plano 36: sem fatura a pagar numa assinatura em atraso = o primeiro pagamento foi desfeito.
            if (s.PodePagarFatura === false) {
                return { titulo: 'O pagamento foi desfeito', textos: s.PrecoAtual === null || s.PrecoAtual === undefined ? [] : ['Para voltar, assine de novo.'], ...atraso };
            }
            return {
                titulo: 'Pagamento em atraso',
                textos: pagoAte ? [`Pago até ${pagoAte}.`] : [],
                suporte: !s.PodePagarFatura,
                ...atraso,
            };
        }
        case SituacaoPagamento.Confirmado:
            return {
                titulo: 'Pagamento confirmado',
                textos: proxima ? [`Próxima cobrança em ${proxima}.`] : pagoAte ? [`Pago até ${pagoAte}.`] : [],
                ...certo,
            };
        case SituacaoPagamento.EmConfirmacao:
            return {
                titulo: 'Confirmando seu pagamento',
                textos: ['Isso pode levar alguns minutos.'],
                icone: 'heroicons_outline:clock',
                cor: 'text-amber-700',
            };
        default:
            return {
                titulo: 'Assinatura criada',
                textos: primeira && (!proxima || proxima === primeira) ? [`Primeira cobrança em ${primeira}.`]
                    : proxima ? [`Próxima cobrança em ${proxima}.`] : [],
                ...certo,
            };
    }
}

export interface SeloAssinatura {
    texto: string;
    classe: string;
}

/** Campos da assinatura em `Assinante/Listar` e `Obter`. */
export interface DadosSeloAssinatura {
    AssinaturaStatus?: StatusAssinatura | null;
    AssinaturaPagamento?: SituacaoPagamento | null;
    AssinaturaPagoAte?: string | null;
    AssinaturaPrimeiraCobranca?: string | null;
}

const SELO_NEUTRO = 'bg-gray-100 text-gray-800';

/** Selo do Admin. Nulo = nunca assinou (ou pagamento desligado). */
export function seloAssinatura(a: DadosSeloAssinatura): SeloAssinatura | null {
    const pagoAte = formatarData(a.AssinaturaPagoAte);
    switch (a.AssinaturaStatus) {
        case StatusAssinatura.Aguardando:
            return { texto: 'Assinatura não concluída', classe: SELO_NEUTRO };
        case StatusAssinatura.Cancelada:
            return { texto: pagoAte ? `Cancelada, pago até ${pagoAte}` : 'Cancelada', classe: SELO_NEUTRO };
        case StatusAssinatura.Ativa:
        case StatusAssinatura.Atrasada:
            break;
        default:
            return null;
    }
    const pagamento = a.AssinaturaStatus === StatusAssinatura.Atrasada ? SituacaoPagamento.EmAtraso : a.AssinaturaPagamento;
    const primeira = formatarData(a.AssinaturaPrimeiraCobranca);
    if (pagamento === SituacaoPagamento.EmAtraso) {
        return { texto: 'Em atraso', classe: 'bg-red-100 text-red-800' };
    }
    if (pagamento === SituacaoPagamento.Confirmado) {
        return { texto: pagoAte ? `Pago até ${pagoAte}` : 'Pagamento confirmado', classe: 'bg-green-100 text-green-800' };
    }
    if (pagamento === SituacaoPagamento.EmConfirmacao) {
        return { texto: 'Confirmando pagamento', classe: 'bg-amber-100 text-amber-900' };
    }
    return { texto: primeira ? `1ª cobrança em ${primeira}` : 'Assinatura criada', classe: SELO_NEUTRO };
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

export interface SeloCobranca {
    texto: string;
    classe: string;
}

/** Selo de cada cobrança no histórico (plano 36), sempre com texto. */
export function seloCobranca(situacao: SituacaoCobranca): SeloCobranca {
    switch (situacao) {
        case SituacaoCobranca.Paga: return { texto: 'Paga', classe: 'bg-green-100 text-green-800' };
        case SituacaoCobranca.AVencer: return { texto: 'A vencer', classe: SELO_NEUTRO };
        case SituacaoCobranca.Vencida: return { texto: 'Vencida', classe: 'bg-red-100 text-red-800' };
        case SituacaoCobranca.Estornada: return { texto: 'Estornada', classe: SELO_NEUTRO };
        case SituacaoCobranca.Contestada: return { texto: 'Contestada', classe: 'bg-red-100 text-red-800' };
        default: return { texto: 'Em análise', classe: 'bg-amber-100 text-amber-900' };
    }
}

/**
 * Confirmação do cancelamento (planos 36 e 37). `usaAte` é o `UsaAte` da API; sem data e já bloqueada, não há o que avisar.
 * A devolução só é citada para quem tem mês pago ainda valendo (`PagoAte` de hoje em diante). O texto vira HTML no diálogo do Fuse:
 * só entram aqui frases fixas, a data formatada e o link do suporte.
 */
export function mensagemCancelamento(usaAte: string | null | undefined, bloqueada: boolean, pagoAte?: string | null): string {
    const data = formatarData(usaAte);
    const uso = data ? ` Você usa até ${data}.` : bloqueada ? '' : ' Seu acesso pode ser bloqueado agora.';
    const devolucao = pagoAte && pagoAte.slice(0, 10) >= hojeIso()
        ? ` Para desistir em até 7 dias da contratação, fale com o <a class="font-semibold underline" href="${SUPORTE_WHATSAPP}" target="_blank" rel="noopener noreferrer">suporte</a>. Depois disso, o valor pago não é devolvido.`
        : '';
    return `Nenhuma cobrança nova será feita.${uso}${devolucao}`;
}

/** A assinatura precisa do suporte: insistir não resolve. Textos exatos da API (`Assinaturas.MsgPendencia` e `MsgJaTemAssinatura`). */
export function precisaSuporte(texto: string): boolean {
    return texto === 'Encontramos uma pendência na sua assinatura. Fale com o suporte.' || texto === 'Sua conta já tem uma assinatura.';
}

/** Mensagem da API que manda procurar o suporte: a tela mostra o link ao lado, sem mudar o texto. */
export function mencionaSuporte(texto: string | null | undefined): boolean {
    return !!texto && (precisaSuporte(texto) || /suporte/i.test(texto));
}

/** Texto da API (400, 403 e 429; uma mensagem por linha). Nos demais erros (rede, proxy), a mensagem padrão. */
export function textoErroAssinatura(error: any, padrao: string): string {
    const texto = error?.error;
    if ([400, 403, 429].includes(error?.status) && typeof texto === 'string' && texto.trim()) {
        return texto.split('\n').map(l => l.trim()).filter(l => l).join('\n');
    }
    return padrao;
}
