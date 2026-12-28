import { NgClass, NgIf } from '@angular/common';
import { Component, OnDestroy, OnInit, ViewEncapsulation } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { NavigationEnd, Router, RouterModule, RouterOutlet } from '@angular/router';
import { FuseLoadingBarComponent } from '@fuse/components/loading-bar';
import { FuseHorizontalNavigationComponent, FuseNavigationService, FuseVerticalNavigationComponent } from '@fuse/components/navigation';
import { FuseMediaWatcherService } from '@fuse/services/media-watcher';
import { AuthService } from 'app/core/auth/auth.service';
import { UsuarioService } from 'app/core/services/usuario.service';
import { NavigationService } from 'app/core/navigation/navigation.service';
import { Navigation } from 'app/core/navigation/navigation.types';
import { AlterarSenhaDialogComponent } from 'app/layout/common/user/alterar-senha-dialog/alterar-senha-dialog.component';
import { UserComponent } from 'app/layout/common/user/user.component';
import { AssistenteComponent } from 'app/layout/common/assistente/assistente.component';
import { ChatService } from 'app/services/chat.service';
import { AvisosComponent } from 'app/layout/common/avisos/avisos.component';
import { BuscaGlobalComponent } from 'app/layout/common/busca-global/busca-global.component';
import { FecharComEscDirective } from 'app/modules/shared/directives/fechar-com-esc.directive';
import { MenuCadeadoAcessivelDirective } from 'app/modules/shared/directives/menu-cadeado-acessivel.directive';
import { ROLE_NAMES } from 'app/core/constants/RoleNames';
import { PlanoModuloService, ROTA_ASSINATURA } from 'app/core/services/plano-modulo.service';
import { ModuloPlano } from 'app/models/enums/ModuloPlano';
import { AcessoAviso } from 'app/models/enums/AcessoAviso';
import { formatarDiaMes } from 'app/utils/data-evento';
import { Subject, filter, takeUntil } from 'rxjs';

@Component({
    selector     : 'modern-layout',
    templateUrl  : './modern.component.html',
    styleUrls    : ['./modern-component.scss'],
    encapsulation: ViewEncapsulation.None,
    standalone   : true,
    imports      : [FuseLoadingBarComponent, RouterModule, NgIf, NgClass, AssistenteComponent, FuseVerticalNavigationComponent, FuseHorizontalNavigationComponent, MatButtonModule, MatIconModule, UserComponent, AvisosComponent, BuscaGlobalComponent, RouterOutlet, FecharComEscDirective, MenuCadeadoAcessivelDirective],
})
export class ModernLayoutComponent implements OnInit, OnDestroy
{
    telaMd: boolean;
    /** A partir de `lg` a busca vira uma caixa no cabeçalho; abaixo disso é só o ícone (barra sobre o cabeçalho). */
    telaLg: boolean;
    telaXl: boolean;
    /** Assistente com IA: chat ligado na API (status). Só aparece para o Assinante com o módulo Assistente (getter assistenteVisivel). */
    private _chatLigado = false;
    navigation: Navigation = { horizontal: [] };
    private _unsubscribeAll: Subject<any> = new Subject<any>();
    /** O modal de troca obrigatória é aberto uma única vez por instância do layout (F5 recria o layout e reabre). */
    private _trocaSenhaAberta = false;
    /** Id do item pai (ex.: Cadastros) cuja rota filha está ativa; só ele recebe a classe `pai-ativo-item` no wrapper. */
    private _paiAtivoId: string | null = null;
    private _menuOriginal: Navigation['horizontal'] = [];

    /**
     * Constructor
     */
    constructor(
        private _navigationService: NavigationService,
        private _fuseMediaWatcherService: FuseMediaWatcherService,
        private _fuseNavigationService: FuseNavigationService,
        private authService: AuthService,
        private _usuarioService: UsuarioService,
        private _matDialog: MatDialog,
        private _router: Router,
        private _chatService: ChatService,
        private _planoModulo: PlanoModuloService,
    )
    {
    }

    // -----------------------------------------------------------------------------------------------------
    // @ Accessors
    // -----------------------------------------------------------------------------------------------------

    /**
     * Getter for current year
     */
    get currentYear(): number
    {
        return new Date().getFullYear();
    }

    // -----------------------------------------------------------------------------------------------------
    // @ Lifecycle hooks
    // -----------------------------------------------------------------------------------------------------

    /**
     * On init
     */
    ngOnInit(): void
    {
        // Troca obrigatória de senha (ExigirTrocaSenha vindo do login/localStorage): abre o modal sem opção de fechar.
        this._usuarioService.usuario$
            .pipe(takeUntil(this._unsubscribeAll))
            .subscribe(usuario => {
                if (usuario?.ExigirTrocaSenha === true && usuario?.TemSenha !== false && !this._trocaSenhaAberta) {
                    this._trocaSenhaAberta = true;
                    this.abrirTrocaSenhaObrigatoria();
                }
            });

        // Assistente: consulta o status uma vez ao montar o layout do Assinante (falha = desligado). Plano 24: só com o módulo
        // Assistente liberado (os módulos já foram carregados pelo initialDataResolver).
        // Plano 35: bloqueado não chama (402); quando o pagamento libera a conta, liga sem novo login.
        this.iniciarAssistente();
        let bloqueado = this._planoModulo.acessoBloqueado();
        this._planoModulo.alterado$
            .pipe(takeUntil(this._unsubscribeAll))
            .subscribe(() => {
                const antes = bloqueado;
                bloqueado = this._planoModulo.acessoBloqueado();
                if (antes && !bloqueado)
                    this.iniciarAssistente();
            });

        // Subscribe to navigation data
        this._navigationService.navigation$
            .pipe(takeUntil(this._unsubscribeAll))
            .subscribe((navigation: Navigation) =>
            {
                this._menuOriginal = navigation.horizontal ?? [];
                this._paiAtivoId = null;
                this.atualizarPaiAtivo(true);
            });

        this._router.events
            .pipe(filter(e => e instanceof NavigationEnd), takeUntil(this._unsubscribeAll))
            .subscribe(() => this.atualizarPaiAtivo());

        // Subscribe to media changes
        this._fuseMediaWatcherService.onMediaChange$
            .pipe(takeUntil(this._unsubscribeAll))
            .subscribe(({matchingAliases}) =>
            {
                // Check if the screen is small
                this.telaMd = matchingAliases.includes('md');
                this.telaLg = matchingAliases.includes('lg');
                this.telaXl = matchingAliases.includes('xl');
            });
    }

    /**
     * On destroy
     */
    ngOnDestroy(): void
    {
        // Unsubscribe from all subscriptions
        this._unsubscribeAll.next(null);
        this._unsubscribeAll.complete();
    }

    // -----------------------------------------------------------------------------------------------------
    // @ Public methods
    // -----------------------------------------------------------------------------------------------------

    /**
     * Toggle navigation
     *
     * @param name
     */
    toggleNavigation(name: string): void
    {
        // Get the navigation
        const navigation = this._fuseNavigationService.getComponent<FuseVerticalNavigationComponent>(name);

        if ( navigation )
        {
            // Toggle the opened status
            navigation.toggle();
        }
    }

    /** ESC fecha a gaveta do menu (celular), se estiver aberta. */
    fecharGaveta(): void {
        const nav = this._fuseNavigationService.getComponent<FuseVerticalNavigationComponent>('mainNavigation');
        if (nav?.opened) {
            nav.close();
        }
    }

    /** Menu com mais de 6 itens (Organizador): não cabe numa linha com ícones e campo de busca em telas médias. */
    get menuLongo(): boolean {
        return this._menuOriginal.length > 6;
    }

    /** Menu em gaveta: abaixo de `md`; com o menu longo, abaixo de `lg`. */
    get isScreenSmall(): boolean {
        return !this.telaMd || (this.menuLongo && !this.telaLg);
    }

    /** Busca como campo: a partir de `lg`; com o menu longo, a partir de `xl` (antes disso, só o ícone). */
    get buscaEmCampo(): boolean {
        return this.menuLongo ? this.telaXl : this.telaLg;
    }

    /** Rota da tela inicial da role logada (link real do logo). */
    get rotaInicio(): string {
        return this.authService.getRotaInicial();
    }

    /** Plano 24: painel Assistente = Assinante com o módulo liberado e o chat ligado. Some na hora se o plano perder o módulo. */
    get assistenteVisivel(): boolean {
        return this._chatLigado && this.ehAssinante && !this.bloqueado && this._planoModulo.Liberado(ModuloPlano.Assistente);
    }

    /** Plano 24: sino de avisos (com o convite do app instalado) só com o módulo Avisos. */
    get avisosVisivel(): boolean {
        return this.ehAssinante && !this.bloqueado && this._planoModulo.Liberado(ModuloPlano.Avisos);
    }

    /** Plano 35: conta bloqueada por falta de pagamento (cabeçalho sem busca, sino e Assistente, que dariam 402). */
    get bloqueado(): boolean {
        return this.ehAssinante && this._planoModulo.acessoBloqueado();
    }

    /** Plano 35: faixa do acesso: bloqueio ou aviso antes dele (null = sem faixa). Minha assinatura tem o próprio aviso de bloqueio. */
    get avisoAcesso(): string | null {
        if (!this.ehAssinante)
            return null;
        if (this.bloqueado)
            return this._router.url.startsWith(ROTA_ASSINATURA) ? null : 'Seu acesso está bloqueado. Seus dados estão guardados.';
        const ate = formatarDiaMes(this._planoModulo.acessoAte());
        switch (this._planoModulo.acessoAviso())
        {
            case AcessoAviso.TesteTerminando:
                return ate ? `Seu teste grátis termina em ${ate}.` : null;
            case AcessoAviso.PagamentoPendente:
                return `Ainda não recebemos o pagamento.${ate ? ` Seu acesso continua até ${ate}.` : ''}`;
            default:
                return null;
        }
    }

    /** Sino de avisos, busca global e Assistente são só do Assinante (o Fotógrafo recebe 403 nos endpoints do coordenador); o Admin mantém o cabeçalho enxuto. */
    get ehAssinante(): boolean {
        return this.authService.getUserRole() === ROLE_NAMES.Assinante;
    }

    private _assistenteIniciado = false;

    private iniciarAssistente(): void {
        if (this._assistenteIniciado || !this.ehAssinante || this.bloqueado || !this._planoModulo.Liberado(ModuloPlano.Assistente))
            return;
        this._assistenteIniciado = true;
        this._chatService.status$
            .pipe(takeUntil(this._unsubscribeAll))
            .subscribe(status => (this._chatLigado = status?.Ligado === true));
        this._chatService.CarregarStatus();
    }

    private atualizarPaiAtivo(forcar = false): void {
        const url = this._router.url.split(/[?#]/)[0];
        const ativo = this._menuOriginal.find(item =>
            (item.children ?? []).some(f => !!f.link && (url === f.link || url.startsWith(f.link + '/'))))?.id ?? null;
        if (!forcar && ativo === this._paiAtivoId) {
            return;
        }
        this._paiAtivoId = ativo;
        // Novo array (o menu é OnPush): só o pai ativo ganha a classe de destaque.
        this.navigation = {
            ...this.navigation,
            horizontal: this._menuOriginal.map(item => item.id === ativo
                ? { ...item, classes: { ...item.classes, wrapper: 'pai-ativo-item' } }
                : item),
        };
    }

    private abrirTrocaSenhaObrigatoria(): void {
        this._matDialog.open(AlterarSenhaDialogComponent, {
            width: '380px',
            maxWidth: '95vw',
            autoFocus: 'first-tabbable',
            disableClose: true, // ESC e clique no fundo não fecham
            data: { obrigatorio: true },
        });
    }
}
