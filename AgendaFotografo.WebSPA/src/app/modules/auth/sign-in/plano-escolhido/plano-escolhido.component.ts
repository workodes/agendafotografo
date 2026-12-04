import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { diasGratisPlano, sufixoPlano, valorPlano } from 'app/utils/plano-vitrine';

export type EstadoVitrine = 'carregando' | 'ok' | 'erro';

/**
 * Plano escolhido no topo da aba Cadastro e da etapa "Complete seu cadastro" (plano 26): nome, valor (/mês, /ano ou "Grátis"),
 * "N dias grátis" e o lápis "Trocar plano", que abre o modal dos planos. Enquanto a vitrine carrega, esqueleto;
 * se falhar, a mensagem com "Tentar de novo" (quem bloqueia "Criar conta" e o Google é a tela).
 */
@Component({
    selector: 'app-plano-escolhido',
    standalone: true,
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [MatIconModule],
    template: `
        <section class="mb-5" [attr.aria-labelledby]="idBase + '-rotulo'" [attr.aria-busy]="estado === 'carregando'">
            <p [id]="idBase + '-rotulo'" class="qc-rotulo">Plano</p>
            @if (estado === 'carregando') {
                <div role="status" class="flex animate-pulse items-center gap-3 rounded-xl border-2 border-[#f0e2d6] bg-white px-3 py-3">
                    <span class="sr-only">Carregando os planos...</span>
                    <div class="flex-1" aria-hidden="true">
                        <div class="h-4 w-2/5 rounded bg-[#f0e2d6]"></div>
                        <div class="mt-2 h-3 w-3/5 rounded bg-[#f0e2d6]"></div>
                    </div>
                    <div class="h-11 w-11 rounded-lg bg-[#f0e2d6]" aria-hidden="true"></div>
                </div>
            } @else if (estado === 'erro' || !plano) {
                <div role="alert" class="rounded-xl border border-red-300 bg-red-50 px-3 py-3 text-sm text-red-800">
                    <p class="flex items-start gap-2 font-medium">
                        <mat-icon class="icon-size-5 shrink-0 text-current" [svgIcon]="'heroicons_solid:exclamation-circle'"></mat-icon>
                        <span>Não foi possível carregar os planos.</span>
                    </p>
                    <button type="button" class="qc-btn qc-btn-fantasma mt-3 w-full sm:w-auto" (click)="tentarDeNovo.emit()">Tentar de novo</button>
                </div>
            } @else {
                <div class="flex items-center gap-3 rounded-xl border-2 border-[#c2410c] bg-[#fff7ed] py-2 pl-3 pr-1">
                    <div class="min-w-0 flex-1">
                        <p [id]="idBase + '-nome'" class="break-words text-base font-bold leading-tight text-[#431407]">{{ plano.PLA_NOME }}</p>
                        <p class="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm">
                            <span class="font-semibold text-[#431407]">{{ valor }}<span class="font-normal text-[#57534e]">{{ sufixo }}</span></span>
                            @if (dias) {
                                <span class="rounded-full bg-[#ffedd5] px-2 py-0.5 text-xs font-bold text-[#9a3412]">{{ dias }}</span>
                            }
                        </p>
                    </div>
                    <button type="button" aria-label="Trocar plano" [attr.aria-describedby]="idBase + '-nome'" [disabled]="desabilitado"
                        class="flex h-11 w-11 shrink-0 items-center justify-center rounded-lg text-[#7c2d12] hover:bg-[#ffedd5] disabled:cursor-not-allowed disabled:opacity-60"
                        (click)="trocar.emit()">
                        <mat-icon class="icon-size-5 text-current" [svgIcon]="'heroicons_outline:pencil-square'"></mat-icon>
                    </button>
                </div>
                @if (nota) {
                    <p role="status" class="mt-2 flex items-start gap-2 rounded-lg border border-amber-300 bg-amber-50 px-3 py-2 text-sm text-amber-900">
                        <mat-icon class="icon-size-5 shrink-0 text-current" [svgIcon]="'heroicons_solid:information-circle'"></mat-icon>
                        <span>{{ nota }}</span>
                    </p>
                }
            }
        </section>
    `,
})
export class PlanoEscolhidoComponent {
    @Input() plano: VitrinePlano | null = null;
    @Input() estado: EstadoVitrine = 'carregando';
    /** Nota do ?plano= fora da vitrine ("Esse plano não está disponível; mostramos o ..."). */
    @Input() nota = '';
    @Input() desabilitado = false;
    /** Prefixo dos ids (a aba Cadastro e a etapa do Google têm cada uma o seu). */
    @Input() idBase = 'plano-escolhido';
    @Output() trocar = new EventEmitter<void>();
    @Output() tentarDeNovo = new EventEmitter<void>();

    get valor(): string {
        return this.plano ? valorPlano(this.plano) : '';
    }

    get sufixo(): string {
        return this.plano ? sufixoPlano(this.plano) : '';
    }

    get dias(): string {
        return this.plano ? diasGratisPlano(this.plano) : '';
    }
}
