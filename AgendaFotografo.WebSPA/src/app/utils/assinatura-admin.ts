// Regras puras das telas do Admin sobre pagamento (plano 37): selos e textos das confirmações.
import { AcessoPagamento } from 'app/models/enums/AcessoPagamento';
import { MOTIVO_BLOQUEIO_ROTULO, MotivoBloqueio } from 'app/models/enums/MotivoBloqueio';
import { PENDENCIA_ASSINATURA_ROTULO, PendenciaAssinatura } from 'app/models/enums/PendenciaAssinatura';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { SeloAssinatura } from './assinatura';
import { formatarData, hojeIso } from './data-evento';

/** Texto exato da API (`Assinaturas.MsgAdminTemAssinatura`): a tela estava desatualizada. */
export const MSG_ASSINATURA_ATIVA = 'Esta conta tem uma assinatura ativa. Cancele a assinatura antes.';

/** Vigente = Ativa ou Atrasada (`Assinatura.StatusVigentes` da API). */
export function assinaturaVigente(status: StatusAssinatura | null | undefined): boolean {
    return status === StatusAssinatura.Ativa || status === StatusAssinatura.Atrasada;
}

export interface DadosSelosPagamento {
    AcessoPagamento?: AcessoPagamento | null;
    AcessoMotivo?: MotivoBloqueio | null;
    AssinaturaPendencia?: PendenciaAssinatura | null;
}

/**
 * Selos de bloqueio por pagamento e de pendência. O bloqueio por pagamento é laranja, com "pagamento" no texto, para não se confundir com o
 * "Bloqueado pelo Admin" (vermelho, ASS_ATIVO).
 */
export function selosPagamento(a: DadosSelosPagamento): SeloAssinatura[] {
    const selos: SeloAssinatura[] = [];
    if (a.AcessoPagamento) {
        const motivo = MOTIVO_BLOQUEIO_ROTULO[a.AcessoMotivo ?? 0];
        const sera = a.AcessoPagamento === AcessoPagamento.SeraBloqueado;
        selos.push({
            texto: (sera ? 'Será bloqueada ao ligar' : 'Bloqueada por pagamento') + (motivo ? `: ${motivo}` : ''),
            classe: sera ? 'border border-dashed border-amber-500 bg-amber-50 text-amber-900' : 'border border-orange-400 bg-orange-100 text-orange-900',
        });
    }
    if (a.AssinaturaPendencia) {
        selos.push({ texto: PENDENCIA_ASSINATURA_ROTULO[a.AssinaturaPendencia] ?? 'Pendência no Asaas', classe: 'bg-red-100 text-red-800' });
    }
    return selos;
}

export interface DadosCancelamentoAdmin {
    AssinaturaPagoAte?: string | null;
    ASS_TESTE_ATE?: string | null;
}

export type AcaoComCancelamento = 'cancelar' | 'bloquear' | 'plano' | 'gratuito' | 'semPrazo';

/** Último dia garantido depois de cancelar: o maior entre o mês pago e o teste, se ainda não passou. Senão, ''. */
function usaAte(a: DadosCancelamentoAdmin): string {
    const datas = [a.AssinaturaPagoAte, a.ASS_TESTE_ATE]
        .map(d => (d ?? '').slice(0, 10))
        .filter(d => d && d >= hojeIso())
        .sort();
    return formatarData(datas[datas.length - 1]);
}

/** O que o Admin lê antes de cancelar a assinatura de uma conta. Só frases fixas e datas (vai para o innerHTML do diálogo do Fuse). */
export function textoCancelamentoAdmin(a: DadosCancelamentoAdmin, acao: AcaoComCancelamento): string {
    const data = usaAte(a);
    const ate = data ? ` A pessoa usa até ${data}.` : ' Não há mês pago nem teste valendo: o acesso pode ser bloqueado na hora.';
    const depois: Record<AcaoComCancelamento, string> = {
        cancelar: ate,
        bloquear: ' A pessoa perde o acesso na hora.',
        plano: `${ate} Para voltar a pagar, ela precisa assinar de novo.`,
        gratuito: ' No Gratuito não há cobrança, e a conta só vê a agenda.',
        semPrazo: ' Sem prazo, a pessoa usa sem data para terminar e sem cobrança.',
    };
    return `Nenhuma cobrança nova será feita.${depois[acao]} Estorno, se for o caso, é feito no painel do Asaas.`;
}
