import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { RECORRENCIA_PLANO_SUFIXO } from 'app/models/enums/RecorrenciaPlano';
import { formatarMoeda } from 'app/utils/moeda';

// Textos dos planos da vitrine no /sign-up (plano 26). Tudo vem do plano: nada de perfil escolhido à parte.

/** Plano sem valor (o Gratuito ou um plano de valor 0): aparece como "Grátis". */
export function planoSemValor(plano: VitrinePlano): boolean {
    return plano.Gratuito || !(plano.PLA_VALOR > 0);
}

/** Valor do plano ("R$ 49,90") ou "Grátis". */
export function valorPlano(plano: VitrinePlano): string {
    return planoSemValor(plano) ? 'Grátis' : formatarMoeda(plano.PLA_VALOR);
}

/** Sufixo da recorrência ("/mês" ou "/ano"); vazio quando o plano é grátis. */
export function sufixoPlano(plano: VitrinePlano): string {
    return planoSemValor(plano) ? '' : (RECORRENCIA_PLANO_SUFIXO[plano.PLA_RECORRENCIA] ?? '');
}

/** "N dias grátis" quando o plano tem teste (DiasGratis da API); senão vazio. */
export function diasGratisPlano(plano: VitrinePlano): string {
    const dias = plano.DiasGratis ?? 0;
    if (!(dias > 0)) {
        return '';
    }
    return dias === 1 ? '1 dia grátis' : `${dias} dias grátis`;
}

/**
 * Frase abaixo de "Criar conta": Gratuito = "Conta de fotógrafo grátis, sem cartão."; plano com teste = "N dias grátis, sem cartão.";
 * plano de valor 0 = "Grátis, sem cartão.".
 */
export function fraseGratisPlano(plano: VitrinePlano): string {
    if (plano.Gratuito) {
        return 'Conta de fotógrafo grátis, sem cartão.';
    }
    const dias = diasGratisPlano(plano);
    if (dias) {
        return `${dias}, sem cartão.`;
    }
    return planoSemValor(plano) ? 'Grátis, sem cartão.' : 'Sem cartão.';
}
