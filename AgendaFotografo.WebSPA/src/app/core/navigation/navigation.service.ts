import { Injectable } from '@angular/core';
import { FuseNavigationItem } from '@fuse/components/navigation';
import { Navigation } from 'app/core/navigation/navigation.types';
import { cloneDeep } from 'lodash-es';
import { Observable, of, ReplaySubject } from 'rxjs';
import { ModuloPlano, rotuloDoModulo } from 'app/models/enums/ModuloPlano';
import { AuthService } from '../auth/auth.service';
import { ROLE_NAMES } from '../constants/RoleNames';
import { PlanoModuloService } from '../services/plano-modulo.service';
import { UpgradePlanoService } from '../services/upgrade-plano.service';
import { MenuData } from './menu.data';

@Injectable({ providedIn: 'root' })
export class NavigationService {
    private _navigation: ReplaySubject<Navigation> = new ReplaySubject<Navigation>(1);
    public menu: FuseNavigationItem[] = [];

    constructor(
        private _authService: AuthService,
        private _menuData: MenuData,
        private _planoModulo: PlanoModuloService,
        private _upgradePlano: UpgradePlanoService,
    ) {
        // Plano 24: os módulos mudaram (login, F5 ou depois de um 403): remonta o menu sem novo login.
        this._planoModulo.alterado$.subscribe(() => {
            if (this._authService.getUserRole())
                this.get();
        });
        // Plano 27: os cadeados do Gratuito mudaram (carga no F5 ou sign-out): remonta o menu do Fotógrafo.
        this._upgradePlano.alterado$.subscribe(() => {
            if (this._authService.getUserRole() === ROLE_NAMES.Fotografo)
                this.get();
        });
    }

    get navigation$(): Observable<Navigation> {
        return this._navigation.asObservable();
    }

    // Monta o menu conforme a role do token (ver menu.data.ts).
    get(): Observable<Navigation> {
        const role = this._authService.getUserRole();
        const menu = role ? this._menuData.porRole[role] ?? [] : [];
        // Plano 24: o Assinante só vê os itens dos módulos liberados (item com `meta.modulo`); grupo que fica vazio some.
        if (role === ROLE_NAMES.Assinante && this._planoModulo.acessoBloqueado())
            // Plano 35: bloqueado por falta de pagamento: só o que ele ainda pode abrir.
            this.menu = this._menuData.assinanteBloqueado.filter(item => !item.meta?.somenteIndividual || this._planoModulo.Individual());
        else if (role === ROLE_NAMES.Assinante)
            this.menu = this.filtrarPorModulo(menu);
        else if (role === ROLE_NAMES.Fotografo)
            this.menu = [...menu, ...this.itensComCadeado()];
        else
            this.menu = menu;

        const navigation: Navigation = {
            horizontal: cloneDeep(this.menu),
        };

        this._navigation.next(navigation);
        return of(navigation);
    }

    /**
     * Plano 27: um item por módulo que o Admin marcou no Gratuito (ordem do enum), depois de Agenda e Vagas.
     * Sem `link`: o clique abre o modal de venda. Não libera nada (a API segue barrando o módulo).
     * A classe `menu-cadeado-item` (wrapper) dá o visual esmaecido e a acessibilidade por teclado (MenuCadeadoAcessivelDirective).
     */
    private itensComCadeado(): FuseNavigationItem[] {
        return this._upgradePlano.modulosComCadeado().map(modulo => ({
            id: `cadeado-${modulo}`,
            title: rotuloDoModulo(modulo),
            type: 'basic' as const,
            icon: 'heroicons_outline:lock-closed',
            tooltip: 'Disponível nos planos pagos',
            classes: { wrapper: 'menu-cadeado-item' },
            function: () => this._upgradePlano.AbrirModal(modulo),
        }));
    }

    private filtrarPorModulo(itens: FuseNavigationItem[]): FuseNavigationItem[] {
        return itens
            .filter(item => {
                const modulo = item.meta?.modulo as ModuloPlano | undefined;
                // Plano 30: item `meta.somenteOrganizador` some no plano Individual.
                if (item.meta?.somenteOrganizador && this._planoModulo.Individual())
                    return false;
                return !modulo || this._planoModulo.Liberado(modulo);
            })
            .map(item => item.children ? { ...item, children: this.filtrarPorModulo(item.children) } : item)
            .filter(item => !item.children || item.children.length > 0);
    }
}
