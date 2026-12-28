// Tela mostrada na aba do pagamento enquanto a API prepara o link do Asaas (plano 33).
// A aba é um about:blank da mesma origem, fora do Angular: estilos próprios, com as cores do tema.
// Nada é baixado nela: a logo vai pronta (data:), carregada antes por `prepararLogo`, e a letra é a do aparelho.
// Só createElement e textContent: o nome do plano nunca vira HTML.

const ESTILO = `
* { box-sizing: border-box; margin: 0; }
body { min-height: 100vh; min-height: 100dvh; display: flex; align-items: center; justify-content: center; padding: 24px;
    background: #FFF7ED; color: #44403C; font: 400 16px/1.5 system-ui, -apple-system, 'Segoe UI', sans-serif; }
main { width: 100%; max-width: 420px; padding: 40px 28px 28px; border: 1px solid #F0E2D6; border-radius: 20px; background: #fff;
    box-shadow: 0 10px 30px -10px rgba(67, 20, 7, .35); text-align: center; }
img, .marca { display: block; width: 150px; height: auto; margin: 0 auto 32px; }
.marca { color: #7C2D12; font-size: 26px; font-weight: 800; }
.giro { width: 44px; height: 44px; margin: 0 auto 24px; border: 4px solid #FFEDD5; border-top-color: #C2410C; border-radius: 50%;
    animation: giro 1s linear infinite; }
@keyframes giro { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) { .giro { animation-duration: 4s; } }
h1 { color: #431407; font-size: 22px; line-height: 1.3; font-weight: 700; }
.texto { margin-top: 8px; }
.plano { display: flex; justify-content: space-between; gap: 16px; margin-top: 28px; padding-top: 20px; border-top: 1px solid #F0E2D6;
    text-align: left; font-weight: 600; }
.plano span { min-width: 0; overflow-wrap: anywhere; }
.plano span + span { flex-shrink: 0; }
`;

let logoPronta = '';

/** Chamar ao abrir a tela da assinatura. Sem a logo, a aba mostra o nome em texto. */
export async function prepararLogo(): Promise<void> {
    if (logoPronta) {
        return;
    }
    try {
        const resposta = await fetch(new URL('assets/images/logo/logo.png', document.baseURI));
        if (!resposta.ok) {
            return;
        }
        const leitor = new FileReader();
        leitor.onload = () => (logoPronta = String(leitor.result));
        leitor.readAsDataURL(await resposta.blob());
    } catch {
        // Fica o nome em texto.
    }
}

export function desenharAbaPagamento(aba: Window, planoNome: string, valor: string, titulo = 'Preparando seu pagamento'): void {
    const doc = aba.document;
    const criar = (tag: string, texto = '', classe = ''): HTMLElement => {
        const el = doc.createElement(tag);
        el.textContent = texto;
        if (classe) {
            el.className = classe;
        }
        return el;
    };

    doc.documentElement.lang = 'pt-BR';
    doc.title = 'Abrindo o pagamento | quemclica';
    const viewport = doc.createElement('meta');
    viewport.name = 'viewport';
    viewport.content = 'width=device-width, initial-scale=1';
    doc.head.append(viewport, criar('style', ESTILO));

    let marca = criar('p', 'quemclica', 'marca');
    if (logoPronta) {
        const logo = doc.createElement('img');
        logo.src = logoPronta;
        logo.alt = 'quemclica';
        marca = logo;
    }
    const giro = criar('div', '', 'giro');
    giro.setAttribute('aria-hidden', 'true');
    const aviso = criar('div');
    aviso.setAttribute('role', 'status');
    aviso.append(
        criar('h1', titulo),
        criar('p', 'Você vai para a página do Asaas, a empresa que processa os pagamentos do quemclica.', 'texto'),
    );
    const plano = criar('p', '', 'plano');
    plano.append(criar('span', planoNome), criar('span', valor));

    const main = criar('main');
    main.append(marca, giro, aviso, plano);
    doc.body.replaceChildren(main);
}
