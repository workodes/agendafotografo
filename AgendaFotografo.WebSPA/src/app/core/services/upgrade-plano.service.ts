import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { FuseNavigationService, FuseVerticalNavigationComponent } from '@fuse/components/navigation';
import { TrocarPlanoModel } from 'app/models/DTOs/requests/TrocarPlanoModel';
import { ModulosCadeado } from 'app/models/DTOs/responses/ModulosCadeado';
import { TrocarPlanoResponse } from 'app/models/DTOs/responses/TrocarPlanoResponse';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { environment } from 'environments/environment';
import { Observable, Subject, catchError, finalize, map, of, shareReplay, tap } from 'rxjs';

/**
 * Upgrade da conta Gratuito (plano 27; só a role Fotografo; molde do plano-modulo.service).
 * - `modulosComCadeado`: módulos que o Admin marcou no Gratuito. Viram itens do menu com cadeado (sem liberar o uso) que abrem o modal de venda.
 *   Carregados de `UpgradePlano/Modulos` uma vez a cada entrada no app (F5). Falha = lista vazia: nunca bloqueia nada.
 * - `Planos()` e `Trocar()` são as chamadas do modal; quem decide e reconfere tudo é a API.
 */
@Injectable({ providedIn: 'root' })
export class UpgradePlanoService {
    private _httpClient = inject(HttpClient);
    private _dialog = inject(MatDialog);
    private _fuseNavigation = inject(FuseNavigationService);

    private readonly _modulos = signal<number[]>([]);
    private readonly _alterado = new Subject<void>();
    private _carregadoNestaPagina = false;
    private _carga$: Observable<void> | null = null;
    private _modalAberto = false;

    /** Módulos com cadeado no menu (ordem do enum). */
    readonly modulosComCadeado = this._modulos.asReadonly();
    /** Emite quando a lista muda (o menu é remontado). */
    readonly alterado$ = this._alterado.asObservable();

    /** Recarrega de `UpgradePlano/Modulos`. Chamadas simultâneas compartilham a mesma requisição. Nunca dá erro. */
    Carregar(): Observable<void> {
        if (!this._carga$) {
            this._carga$ = this._httpClient.get<ModulosCadeado>(environment.UpgradePlano.modulos).pipe(
                tap(r => this.Definir(Array.isArray(r?.ModulosComCadeado) ? r.ModulosComCadeado : [])),
                map(() => undefined),
                // Falhou: sem cadeados (o menu fica só com Agenda e Vagas); a API barra de qualquer forma.
                catchError(() => {
                    this.Definir([]);
                    return of(undefined);
                }),
                finalize(() => {
                    this._carregadoNestaPagina = true;
                    this._carga$ = null;
                }),
                shareReplay({ bufferSize: 1, refCount: true }),
            );
        }
        return this._carga$;
    }

    /** Carrega uma vez por página (F5 = nova carga). */
    GarantirCarregado(): Observable<void> {
        return this._carregadoNestaPagina ? of(undefined) : this.Carregar();
    }

    /** Sign-out: nada do Gratuito sobra para o próximo login. */
    Limpar(): void {
        const mudou = this._modulos().length > 0;
        this._modulos.set([]);
        this._carregadoNestaPagina = false;
        this._carga$ = null;
        if (mudou) {
            this._alterado.next();
        }
    }

    /** Planos Individuais da oferta (mesmo formato da vitrine). Uma busca a cada abertura do modal. */
    Planos(): Observable<VitrinePlano[]> {
        return this._httpClient.get<VitrinePlano[]>(environment.UpgradePlano.planos);
    }

    /** Passa a conta para o plano escolhido. Depois do 200 a sessão cai: a pessoa precisa entrar de novo. */
    Trocar(planoId: string): Observable<TrocarPlanoResponse> {
        const body: TrocarPlanoModel = { PlanoId: planoId };
        return this._httpClient.post<TrocarPlanoResponse>(environment.UpgradePlano.trocar, body, {
            headers: { 'Content-Type': 'application/json' },
        });
    }

    /** Abre o modal de venda do módulo clicado (fecha antes a gaveta do menu no celular). Um modal por vez. */
    AbrirModal(modulo: number): void {
        if (this._modalAberto) {
            return;
        }
        this._modalAberto = true;
        this.fecharGaveta();
        import('app/modules/fotografo/upgrade-plano-dialog/upgrade-plano-dialog.component')
            .then(m => {
                this._dialog
                    .open(m.UpgradePlanoDialogComponent, { ...m.UPGRADE_PLANO_DIALOG_CONFIG, data: { modulo } })
                    .afterClosed()
                    .subscribe(() => (this._modalAberto = false));
            })
            .catch(() => (this._modalAberto = false));
    }

    private Definir(modulos: number[]): void {
        const nova = [...modulos].sort((a, b) => a - b);
        const atual = this._modulos();
        const mudou = nova.length !== atual.length || nova.some((v, i) => v !== atual[i]);
        this._modulos.set(nova);
        if (mudou) {
            this._alterado.next();
        }
    }

    /** No celular o menu é uma gaveta sobre a tela: fecha para o modal não abrir por baixo dela. No desktop não faz nada. */
    private fecharGaveta(): void {
        const nav = this._fuseNavigation.getComponent<FuseVerticalNavigationComponent>('mainNavigation');
        if (nav?.opened) {
            nav.close();
        }
    }
}
