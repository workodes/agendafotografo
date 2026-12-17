/* eslint-disable @typescript-eslint/naming-convention */
// Espelha AgendaFotografo.Domain/Enums/ModuloPlano.cs (plano 24). Os valores numéricos fazem parte do contrato com a API.
// Módulo novo: uma linha aqui (com o mesmo número do C#) e o rótulo abaixo; a tela de planos lista o catálogo que vem da API.
export enum ModuloPlano {
    Inicio = 1,
    VisaoSemana = 2,
    // 3: reservado (era Pendências, que virou base no ajuste 1 do plano 24); não reutilizar o número.
    LinkPublico = 4,
    Avisos = 5,
    Assistente = 6,
    Financeiro = 7,
    Candidaturas = 8,
}

// Mesmos nomes do [Description] do C#: a API monta o 403 com eles ("<Nome> não está disponível no seu plano.").
export const MODULO_PLANO_ROTULO: Record<number, string> = {
    [ModuloPlano.Inicio]: 'Início',
    [ModuloPlano.VisaoSemana]: 'Visão da semana',
    [ModuloPlano.LinkPublico]: 'Link público',
    [ModuloPlano.Avisos]: 'Avisos',
    [ModuloPlano.Assistente]: 'Assistente',
    [ModuloPlano.Financeiro]: 'Financeiro',
    [ModuloPlano.Candidaturas]: 'Candidaturas',
};

// Ícone (heroicons_outline) de cada módulo nos cartões da ficha do plano. Módulo sem ícone usa o genérico.
export const MODULO_PLANO_ICONE: Record<number, string> = {
    [ModuloPlano.Inicio]: 'heroicons_outline:home',
    [ModuloPlano.VisaoSemana]: 'heroicons_outline:sun',
    [ModuloPlano.LinkPublico]: 'heroicons_outline:link',
    [ModuloPlano.Avisos]: 'heroicons_outline:bell',
    [ModuloPlano.Assistente]: 'heroicons_outline:sparkles',
    [ModuloPlano.Financeiro]: 'heroicons_outline:banknotes',
    [ModuloPlano.Candidaturas]: 'heroicons_outline:hand-raised',
};

// Textos de venda do modal de upgrade da conta Gratuito (plano 27, D7). Sem preço escrito: valor e dias vêm da API.
// Módulo novo sem texto aqui usa o genérico (MODULO_PLANO_VENDA_GENERICO).
export const MODULO_PLANO_VENDA: Record<number, string> = {
    [ModuloPlano.Inicio]: 'Um painel com os números do mês, para ver como está a sua agenda num relance.',
    [ModuloPlano.VisaoSemana]: 'Veja a semana inteira de uma vez: quem está livre e quem está em conflito.',
    [ModuloPlano.LinkPublico]: 'Compartilhe a ficha do evento por um link protegido por um código de 4 números.',
    [ModuloPlano.Avisos]: 'O sino avisa o que pede a sua atenção, sem você precisar procurar.',
    [ModuloPlano.Assistente]: 'Cole a mensagem do WhatsApp ou envie o flyer e o evento é montado para você conferir.',
    [ModuloPlano.Financeiro]: 'Controle receitas, despesas e gastos fixos, que viram despesa sozinhos todo mês.',
    [ModuloPlano.Candidaturas]: 'Abra vagas nos eventos: a equipe se candidata e você escolhe quem escala.',
};

export const MODULO_PLANO_VENDA_GENERICO = 'Recurso disponível nos planos pagos do quemclica.';

/** Nome do módulo para o menu e o modal (módulo que o SPA ainda não conhece vira um nome genérico). */
export function rotuloDoModulo(modulo: number): string {
    return MODULO_PLANO_ROTULO[modulo] ?? 'Recurso dos planos pagos';
}

/** Texto de venda do módulo, ou o genérico. */
export function textoVendaModulo(modulo: number): string {
    return MODULO_PLANO_VENDA[modulo] ?? MODULO_PLANO_VENDA_GENERICO;
}

/** Texto padrão do 403 de módulo: "<Nome> não está disponível no seu plano." */
export const SUFIXO_BLOQUEIO_MODULO = ' não está disponível no seu plano.';

/** Plano 30: 403 de recurso de equipe, no plural ("Organizadores não estão disponíveis no seu plano."). */
export const SUFIXO_BLOQUEIO_RECURSO_PLURAL = ' não estão disponíveis no seu plano.';

/** Lê o módulo a partir do texto do 403 da API (nulo se o texto não for de módulo ou o nome não for conhecido). */
export function moduloDoBloqueio(texto: unknown): ModuloPlano | null {
    if (typeof texto !== 'string' || !texto.endsWith(SUFIXO_BLOQUEIO_MODULO)) {
        return null;
    }
    const nome = texto.slice(0, -SUFIXO_BLOQUEIO_MODULO.length).trim();
    const achado = Object.entries(MODULO_PLANO_ROTULO).find(([, rotulo]) => rotulo === nome);
    return achado ? (Number(achado[0]) as ModuloPlano) : null;
}

/**
 * O texto é o 403 do plano: de módulo ("... não está disponível no seu plano.", mesmo com nome que o SPA ainda não conhece) ou de recurso de
 * equipe do plano Individual (plano 30: "... não estão disponíveis no seu plano.").
 */
export function ehBloqueioDeModulo(texto: unknown): boolean {
    return typeof texto === 'string' && (texto.endsWith(SUFIXO_BLOQUEIO_MODULO) || texto.endsWith(SUFIXO_BLOQUEIO_RECURSO_PLURAL));
}
