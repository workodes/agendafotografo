import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, ViewChild, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Router } from '@angular/router';
import { AuthService } from 'app/core/auth/auth.service';
import { CHAVE_PLANO_ALTERADO, CHAVE_PLANO_BLOQUEADO } from 'app/core/auth/plano-alterado';
import { UpgradePlanoService } from 'app/core/services/upgrade-plano.service';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { rotuloDoModulo, textoVendaModulo } from 'app/models/enums/ModuloPlano';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { diasGratisPlano, sufixoPlano, valorPlano } from 'app/utils/plano-vitrine';

export interface UpgradePlanoDialogData {
    /** Módulo (enum ModuloPlano) do item com cadeado clicado. */
    modulo: number;
}

/** Até 720 px; no celular, 95% da largura. O foco inicial vai para o título (sem autoFocus do Material). */
export const UPGRADE_PLANO_DIALOG_CONFIG = {
    width: '720px',
    maxWidth: '95vw',
    autoFocus: false,
    restoreFocus: true,
    ariaLabelledBy: 'upgrade-plano-titulo',
} as const;

type Estado = 'carregando' | 'lista' | 'confirmacao' | 'salvando' | 'concluido' | 'vazio' | 'erro';

// Texto exato da API quando o plano deixou de estar na oferta: recarrega a lista e volta a ela com a mensagem.
const MSG_PLANO_INDISPONIVEL = 'Este plano não está disponível. Escolha outro plano.';

/**
 * Modal de venda da conta Gratuito (plano 27): ao clicar num item do menu com cadeado, mostra os planos Individuais da oferta e,
 * depois da confirmação, passa a conta para o plano escolhido (`UpgradePlano/Trocar`). Estados: carregando, lista, confirmação,
 * salvando, concluído, vazio e erro. Depois do sucesso a sessão da API cai: o modal grava o aviso em `sessionStorage`
 * e, ao fechar (botão, ESC ou clique fora), faz o sign-out local e leva ao /sign-in sem esperar o 401.
 * Sem preço escrito em texto: valor e dias vêm da API.
 */
@Component({
    selector: 'app-upgrade-plano-dialog',
    standalone: true,
    changeDetection: ChangeDetectionStrategy.OnPush,
    imports: [MatDialogModule, MatIconModule, MatProgressSpinnerModule],
    templateUrl: './upgrade-plano-dialog.component.html',
})
export class UpgradePlanoDialogComponent {
    private _ref = inject(MatDialogRef<UpgradePlanoDialogComponent>);
    private _upgrade = inject(UpgradePlanoService);
    private _auth = inject(AuthService);
    private _router = inject(Router);
    private _destroyRef = inject(DestroyRef);
    private readonly _data = inject<UpgradePlanoDialogData>(MAT_DIALOG_DATA);

    @ViewChild('titulo') set titulo(el: ElementRef<HTMLElement> | undefined) {
        this._titulo = el;
    }
    private _titulo?: ElementRef<HTMLElement>;

    readonly estado = signal<Estado>('carregando');
    readonly planos = signal<VitrinePlano[]>([]);
    readonly escolhido = signal<VitrinePlano | null>(null);
    /** Mensagem de erro/aviso mostrada na lista ou na confirmação (role="alert"). */
    readonly mensagem = signal('');
    /** Plano em que a conta está agora (nome devolvido pela API no sucesso). */
    readonly planoNovo = signal('');

    readonly moduloRotulo = rotuloDoModulo(this._data.modulo);
    readonly textoVenda = textoVendaModulo(this._data.modulo);

    readonly valor = valorPlano;
    readonly sufixo = sufixoPlano;
    readonly dias = diasGratisPlano;

    constructor() {
        this.carregar();
        // Fechar de qualquer jeito (botão, ESC ou clique fora) depois do sucesso leva ao login.
        this._ref.afterClosed().subscribe(() => {
            if (this.estado() === 'concluido') {
                this.sairParaLogin();
            }
        });
    }

    get tituloTexto(): string {
        switch (this.estado()) {
            case 'confirmacao': return 'Confirme a troca de plano';
            case 'salvando': return 'Trocando o seu plano';
            case 'concluido': return 'Plano alterado';
            default: return `Desbloqueie o ${this.moduloRotulo}`;
        }
    }

    carregar(): void {
        this.mudar('carregando');
        this._upgrade.Planos().pipe(takeUntilDestroyed(this._destroyRef)).subscribe({
            next: lista => {
                const planos = Array.isArray(lista) ? lista : [];
                this.planos.set(planos);
                this.mudar(planos.length ? 'lista' : 'vazio');
            },
            error: () => this.mudar('erro'),
        });
    }

    escolher(plano: VitrinePlano): void {
        this.escolhido.set(plano);
        this.mensagem.set('');
        this.mudar('confirmacao');
    }

    voltar(): void {
        this.mensagem.set('');
        this.mudar('lista');
    }

    confirmar(): void {
        const plano = this.escolhido();
        if (!plano || this.estado() !== 'confirmacao') {
            return;
        }
        this.mensagem.set('');
        // Durante a chamada não dá para fechar (ESC, clique fora ou X).
        this._ref.disableClose = true;
        this.mudar('salvando');
        this._upgrade.Trocar(plano.Id).pipe(takeUntilDestroyed(this._destroyRef)).subscribe({
            next: r => {
                this._ref.disableClose = false;
                this.planoNovo.set(r?.PlanoNome || plano.PLA_NOME);
                // Só o nome do plano; lido e apagado pela tela de login.
                try {
                    sessionStorage.setItem(CHAVE_PLANO_ALTERADO, this.planoNovo());
                    if (plano.BloqueadoAtePagar) {
                        sessionStorage.setItem(CHAVE_PLANO_BLOQUEADO, '1');
                    } else {
                        sessionStorage.removeItem(CHAVE_PLANO_BLOQUEADO);
                    }
                } catch {
                    /* sem sessionStorage: o login abre sem o aviso */
                }
                this.mudar('concluido');
            },
            error: error => {
                this._ref.disableClose = false;
                if (error?.error === MSG_PLANO_INDISPONIVEL) {
                    this.escolhido.set(null);
                    this.recarregarComAviso(MSG_PLANO_INDISPONIVEL);
                    return;
                }
                this.mensagem.set(mensagemErro(error, 'Não foi possível trocar de plano. Tente de novo.'));
                this.mudar('confirmacao');
            },
        });
    }

    fechar(): void {
        if (this.estado() !== 'salvando') {
            this._ref.close();
        }
    }

    /** "Entrar de novo": fecha o modal; o afterClosed faz o sign-out e a navegação. */
    entrarDeNovo(): void {
        this._ref.close();
    }

    /** O plano saiu da oferta: busca a lista de novo e volta a ela com a mensagem da API. */
    private recarregarComAviso(aviso: string): void {
        this.mudar('carregando');
        this._upgrade.Planos().pipe(takeUntilDestroyed(this._destroyRef)).subscribe({
            next: lista => {
                const planos = Array.isArray(lista) ? lista : [];
                this.planos.set(planos);
                if (planos.length) {
                    this.mensagem.set(aviso);
                    this.mudar('lista');
                } else {
                    this.mudar('vazio');
                }
            },
            error: () => this.mudar('erro'),
        });
    }

    private sairParaLogin(): void {
        this._auth.signOut();
        this._router.navigate(['/sign-in']);
    }

    /** Troca de estado e leva o foco ao título (leitor de tela anuncia o novo passo). */
    private mudar(estado: Estado): void {
        this.estado.set(estado);
        setTimeout(() => this._titulo?.nativeElement.focus());
    }
}
