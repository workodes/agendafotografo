import { formatarDataIso, parseDataIso } from './data-evento';

// Textos da tela "Uso das contas" (plano 29). As datas chegam ISO sem fuso ("yyyy-MM-dd'T'HH:mm:ss"): nunca usar new Date(iso).

/** Dias corridos entre o dia de `iso` e hoje (dia civil local). Nulo se a data for inválida; nunca negativo. */
export function diasDesde(iso: string | null | undefined, hoje: string = formatarDataIso(new Date())): number | null {
    const d = parseDataIso(iso);
    const h = parseDataIso(hoje);
    if (!d || !h) {
        return null;
    }
    // Date.UTC evita o erro de uma hora na virada do horário de verão.
    const ms = Date.UTC(h.getFullYear(), h.getMonth(), h.getDate()) - Date.UTC(d.getFullYear(), d.getMonth(), d.getDate());
    return Math.max(Math.round(ms / 86400000), 0);
}

/** "hoje", "ontem" ou "há N dias". */
export function textoHa(dias: number | null): string {
    if (dias === null) {
        return '';
    }
    if (dias === 0) {
        return 'hoje';
    }
    return dias === 1 ? 'ontem' : `há ${dias} dias`;
}

/** "Candidatou-se hoje / ontem / há N dias" ou "Sem candidaturas" (conta Gratuito, que não tem selo). */
export function textoCandidatura(ultimaAcaoEm: string | null | undefined, hoje?: string): string {
    const dias = diasDesde(ultimaAcaoEm, hoje);
    return dias === null ? 'Sem candidaturas' : `Candidatou-se ${textoHa(dias)}`;
}

/** "dd/MM/yyyy HH:mm" de um ISO sem fuso; vazio se inválido. */
export function formatarDataHora(iso: string | null | undefined): string {
    const m = /^(\d{4})-(\d{2})-(\d{2})[T ](\d{2}):(\d{2})/.exec(iso ?? '');
    return m ? `${m[3]}/${m[2]}/${m[1]} ${m[4]}:${m[5]}` : '';
}

/** "HH:mm" de um ISO sem fuso; vazio se inválido. */
export function horaDoIso(iso: string | null | undefined): string {
    const m = /[T ](\d{2}):(\d{2})/.exec(iso ?? '');
    return m ? `${m[1]}:${m[2]}` : '';
}

/** "yyyy-MM-dd" de um ISO sem fuso; vazio se inválido. */
export function diaDoIso(iso: string | null | undefined): string {
    const m = /^(\d{4}-\d{2}-\d{2})/.exec(iso ?? '');
    return m ? m[1] : '';
}
