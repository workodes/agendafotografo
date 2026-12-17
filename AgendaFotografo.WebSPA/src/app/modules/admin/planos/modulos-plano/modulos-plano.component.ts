import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { ModuloCatalogoItem } from 'app/models/DTOs/responses/ModulosCatalogo';
import { MODULO_PLANO_ICONE } from 'app/models/enums/ModuloPlano';
import { TipoPlano } from 'app/models/enums/TipoPlano';

// "Módulos liberados neste plano" (plano 24, desenho do AgroGestor): um cartão por módulo do catálogo da API, com o
// mat-slide-toggle; não liberado fica em cinza com cadeado. "Marcar todos" / "Limpar" e o selo "N de M liberados".
// Embaixo, o bloco fixo "Sempre liberados" (só texto). Componente de apresentação: quem guarda a seleção é a ficha.
// Plano 27, `modoVitrine` (ficha do Gratuito): marcado = aparece no menu da conta Gratuito com cadeado, sem liberar o uso; troca os
// textos (título, selo, status), explica isso numa nota e não mostra o bloco "Sempre liberados".
@Component({
    standalone: true,
    selector: 'app-modulos-plano',
    templateUrl: './modulos-plano.component.html',
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [CommonModule, MatButtonModule, MatIconModule, MatSlideToggleModule],
})
export class ModulosPlanoComponent {
    /** Catálogo completo da API; o componente esconde os módulos só do Organizador quando o plano é Individual (ou modoVitrine). */
    @Input() catalogo: ModuloCatalogoItem[] = [];
    /** Plano 30: tipo escolhido na ficha (TipoPlano; nulo = ainda sem tipo, mostra tudo). Individual e o Gratuito não mostram `SoOrganizador`. */
    @Input() tipo: number | null = null;
    @Input() sempreLiberados: string[] = [];
    @Input() selecionados: number[] = [];
    @Input() desabilitado = false;
    /** Plano 27: ficha do Gratuito (módulos no menu com cadeado, sem "Sempre liberados"). */
    @Input() modoVitrine = false;
    @Output() selecionadosChange = new EventEmitter<number[]>();

    /** Módulos que cabem no tipo do plano (Individual, inclusive Gratuito em modoVitrine, sem os `SoOrganizador`). */
    get visiveis(): ModuloCatalogoItem[] {
        const individual = this.modoVitrine || this.tipo === TipoPlano.Individual;
        return individual ? this.catalogo.filter(m => !m.SoOrganizador) : this.catalogo;
    }

    get totalLiberados(): number {
        return this.visiveis.filter(m => this.liberado(m.Modulo)).length;
    }

    liberado(modulo: number): boolean {
        return this.selecionados.includes(modulo);
    }

    icone(modulo: number): string {
        return MODULO_PLANO_ICONE[modulo] ?? 'heroicons_outline:squares-2x2';
    }

    alternar(modulo: number, ligado: boolean): void {
        const atual = new Set(this.selecionados);
        if (ligado) {
            atual.add(modulo);
        } else {
            atual.delete(modulo);
        }
        this.emitir([...atual]);
    }

    marcarTodos(): void {
        this.emitir(this.visiveis.map(m => m.Modulo));
    }

    limpar(): void {
        this.emitir([]);
    }

    trackModulo(_: number, m: ModuloCatalogoItem): number {
        return m.Modulo;
    }

    private emitir(lista: number[]): void {
        this.selecionadosChange.emit([...lista].sort((a, b) => a - b));
    }
}
