import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, Output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatSnackBar } from '@angular/material/snack-bar';
import { STATUS_EVENTO_COR, STATUS_EVENTO_ORDEM, STATUS_EVENTO_PONTO, STATUS_EVENTO_ROTULO } from 'app/models/enums/StatusEvento';
import { EventoService } from 'app/services/evento.service';
import { mensagemErro } from 'app/utils/mensagem-erro';

// Chip de status do evento com menu (Confirmado, Pendente, Realizado, Cancelado): a troca grava na hora (Evento/AtualizarStatus),
// avisa as telas pelo alterado$ do EventoService (a Agenda recarrega e reordena) e emite o novo status.
// Mesmo desenho do PendenciaStatusChipComponent. O clique não abre a ficha do evento (stopPropagation).
@Component({
    standalone: true,
    selector: 'app-evento-status-chip',
    imports: [CommonModule, MatIconModule, MatMenuModule],
    template: `
        <button type="button" class="leading-none rounded-full pl-3 pr-2 py-1.5 text-xs font-semibold inline-flex items-center gap-1 shrink-0 whitespace-nowrap hover:brightness-95 focus-visible:outline focus-visible:outline-2"
            [ngClass]="cor[status]" [class.opacity-60]="salvando" [disabled]="salvando" [matMenuTriggerFor]="menu"
            [attr.aria-label]="'Status: ' + rotulo[status] + '. Mudar o status do evento'" title="Mudar o status"
            (click)="$event.stopPropagation()" (auxclick)="$event.stopPropagation()" (keydown.enter)="$event.stopPropagation()">
            {{ rotulo[status] }}
            <mat-icon class="icon-size-4 text-current" svgIcon="heroicons_mini:chevron-down"></mat-icon>
        </button>
        <mat-menu #menu="matMenu" xPosition="before">
            <button mat-menu-item type="button" *ngFor="let s of lista" (click)="trocar(s, $event)">
                <span class="flex items-center gap-3 w-full">
                    <span class="h-2.5 w-2.5 rounded-full shrink-0" [ngClass]="ponto[s]"></span>
                    <span class="flex-auto" [class.font-semibold]="s === status">{{ rotulo[s] }}</span>
                    <mat-icon *ngIf="s === status" class="icon-size-5 !m-0 text-primary" svgIcon="heroicons_mini:check"></mat-icon>
                </span>
            </button>
        </mat-menu>
    `,
})
export class EventoStatusChipComponent {
    @Input({ required: true }) eventoId!: string;
    @Input({ required: true }) status!: number;
    @Output() alterado = new EventEmitter<number>();

    cor = STATUS_EVENTO_COR;
    ponto = STATUS_EVENTO_PONTO;
    rotulo = STATUS_EVENTO_ROTULO;
    lista = STATUS_EVENTO_ORDEM;
    salvando = false;

    constructor(private _service: EventoService, private _snackBar: MatSnackBar) { }

    trocar(status: number, event: Event): void {
        event.stopPropagation();
        if (this.salvando || status === this.status) {
            return;
        }
        this.salvando = true;
        this._service.AtualizarStatus(this.eventoId, { EVE_STATUS: status }).subscribe({
            next: () => {
                this.salvando = false;
                this.status = status;
                this.alterado.emit(status);
                this._service.NotificarAlteracao();
            },
            error: error => {
                this.salvando = false;
                this._snackBar.open(mensagemErro(error, 'Não foi possível mudar o status.'), 'X', { duration: 6000 });
            },
        });
    }
}
