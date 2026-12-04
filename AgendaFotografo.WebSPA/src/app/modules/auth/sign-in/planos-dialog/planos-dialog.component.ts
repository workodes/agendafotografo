import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, QueryList, ViewChildren, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { diasGratisPlano, sufixoPlano, valorPlano } from 'app/utils/plano-vitrine';

export interface PlanosDialogData {
    planos: VitrinePlano[];
    selecionadoId: string | null;
}

/** Até 600 px; no celular, 95% da largura. Sem autoFocus do Material: o foco vai para o cartão marcado. */
export const PLANOS_DIALOG_CONFIG = { width: '600px', maxWidth: '95vw', autoFocus: false, restoreFocus: true } as const;

/**
 * Modal "Escolha o plano" do /sign-up (plano 26): os planos da vitrine em cartões num `radiogroup` acessível
 * (Tab entra no grupo; setas movem e marcam; Espaço/Enter marcam). O destaque aparece também em texto ("Recomendado").
 * "Escolher" fecha devolvendo o Id; "Cancelar" (ou ESC) fecha sem nada.
 */
@Component({
    selector: 'app-planos-dialog',
    standalone: true,
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [MatDialogModule, MatIconModule],
    templateUrl: './planos-dialog.component.html',
})
export class PlanosDialogComponent implements AfterViewInit {
    private _ref = inject(MatDialogRef<PlanosDialogComponent, string>);
    readonly data = inject<PlanosDialogData>(MAT_DIALOG_DATA);

    @ViewChildren('cartao') cartoes: QueryList<ElementRef<HTMLElement>>;

    readonly planos = this.data.planos ?? [];
    selecionado: string | null = this.planos.some(p => p.Id === this.data.selecionadoId) ? this.data.selecionadoId : null;

    readonly valor = valorPlano;
    readonly sufixo = sufixoPlano;
    readonly dias = diasGratisPlano;

    /** Sem marcado, só o primeiro cartão entra na ordem do Tab. */
    get indiceFocavel(): number {
        const i = this.planos.findIndex(p => p.Id === this.selecionado);
        return i < 0 ? 0 : i;
    }

    ngAfterViewInit(): void {
        this.cartoes.get(this.indiceFocavel)?.nativeElement.focus();
    }

    marcar(id: string): void {
        this.selecionado = id;
    }

    aoTeclar(evento: KeyboardEvent, indice: number): void {
        if (evento.key === ' ' || evento.key === 'Enter') {
            evento.preventDefault();
            this.marcar(this.planos[indice].Id);
            return;
        }
        const passo = ['ArrowRight', 'ArrowDown'].includes(evento.key) ? 1 : ['ArrowLeft', 'ArrowUp'].includes(evento.key) ? -1 : 0;
        if (!passo) {
            return;
        }
        evento.preventDefault();
        const destino = (indice + passo + this.planos.length) % this.planos.length;
        this.marcar(this.planos[destino].Id);
        this.cartoes.get(destino)?.nativeElement.focus();
    }

    escolher(): void {
        if (this.selecionado) {
            this._ref.close(this.selecionado);
        }
    }

    cancelar(): void {
        this._ref.close();
    }
}
