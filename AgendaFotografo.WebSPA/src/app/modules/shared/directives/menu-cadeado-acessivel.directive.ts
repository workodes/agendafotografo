import { AfterViewInit, Directive, ElementRef, HostListener, NgZone, OnDestroy, inject } from '@angular/core';

/**
 * Teclado e leitor de tela nos itens do menu com cadeado do Gratuito (plano 27).
 *
 * O Fuse renderiza o item que tem `function` e não tem `link` como um `<div>` com `(click)`: ele não entra na ordem do Tab
 * e não responde a Enter/Espaço. Em vez de editar o `src/@fuse`, esta diretiva (no `<fuse-horizontal-navigation>` e no
 * `<fuse-vertical-navigation>` do layout) marca esses itens, identificados pela classe `menu-cadeado-item` do wrapper
 * (`classes.wrapper` do `NavigationService`), com `tabindex="0"`, `role="button"` e um `aria-label`, e transforma Enter e
 * Espaço em clique. Os demais itens do menu não são tocados.
 */
@Directive({
    standalone: true,
    selector: '[appMenuCadeadoAcessivel]',
})
export class MenuCadeadoAcessivelDirective implements AfterViewInit, OnDestroy {
    private static readonly ITEM = '.menu-cadeado-item > div';

    private _host = inject<ElementRef<HTMLElement>>(ElementRef);
    private _zone = inject(NgZone);
    private _observador?: MutationObserver;

    ngAfterViewInit(): void {
        this.ajustar();
        // O menu é remontado (login, F5, sign-out): observa só a inserção de nós, sem rodar a detecção de mudanças do Angular.
        this._zone.runOutsideAngular(() => {
            this._observador = new MutationObserver(() => this.ajustar());
            this._observador.observe(this._host.nativeElement, { childList: true, subtree: true });
        });
    }

    ngOnDestroy(): void {
        this._observador?.disconnect();
    }

    @HostListener('keydown', ['$event'])
    aoTeclar(evento: KeyboardEvent): void {
        const alvo = evento.target as HTMLElement | null;
        if (!alvo?.matches?.(MenuCadeadoAcessivelDirective.ITEM)) {
            return;
        }
        if (evento.key === 'Enter' || evento.key === ' ') {
            evento.preventDefault();
            alvo.click();
        }
    }

    private ajustar(): void {
        this._host.nativeElement.querySelectorAll<HTMLElement>(MenuCadeadoAcessivelDirective.ITEM).forEach(item => {
            if (item.getAttribute('role') === 'button') {
                return;
            }
            const titulo = (item.textContent ?? '').replace(/\s+/g, ' ').trim();
            item.setAttribute('tabindex', '0');
            item.setAttribute('role', 'button');
            item.setAttribute('aria-label', `${titulo}: disponível nos planos pagos. Abre a oferta de planos.`);
        });
    }
}
