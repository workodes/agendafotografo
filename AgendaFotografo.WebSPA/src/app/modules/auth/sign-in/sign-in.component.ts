import { NgIf } from '@angular/common';
import { ChangeDetectorRef, Component, ElementRef, OnDestroy, OnInit, ViewChild, ViewEncapsulation } from '@angular/core';
import { AbstractControl, FormControl, FormsModule, ReactiveFormsModule, UntypedFormBuilder, UntypedFormGroup, ValidationErrors, Validators } from '@angular/forms';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router } from '@angular/router';
import { fuseAnimations } from '@fuse/animations';
import { FuseAlertType } from '@fuse/components/alert';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { Subject, takeUntil } from 'rxjs';
import { PRIVACIDADE_PUBLICADA } from 'app/core/constants/Contato';
import { AuthService, ResultadoAcesso } from 'app/core/auth/auth.service';
import { GoogleIdentityService } from 'app/core/auth/google-identity.service';
import { CHAVE_PLANO_ALTERADO, CHAVE_PLANO_BLOQUEADO } from 'app/core/auth/plano-alterado';
import { QcAuthShellComponent } from 'app/shared/auth-shell/qc-auth-shell.component';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { PlanoService } from 'app/services/plano.service';
import { GenericValidator } from 'app/utils/GenericValidator';
import { emailTolerante, normalizarEmail } from 'app/utils/email-validator';
import { fraseGratisPlano } from 'app/utils/plano-vitrine';
import { EstadoVitrine, PlanoEscolhidoComponent } from './plano-escolhido/plano-escolhido.component';
import { PLANOS_DIALOG_CONFIG, PlanosDialogComponent, PlanosDialogData } from './planos-dialog/planos-dialog.component';
import { ConfirmarEmailComponent } from './confirmar-email/confirmar-email.component';
import { NovaSenhaComponent } from './nova-senha/nova-senha.component';

// Mesma regra da API: DDD + número = 10 ou 11 dígitos (aqui o campo é obrigatório, o required cobre o vazio).
function telefoneValido(control: AbstractControl): ValidationErrors | null {
    const digitos = String(control.value ?? '').replace(/\D/g, '');
    return !digitos || digitos.length === 10 || digitos.length === 11 ? null : { telefone: true };
}

type Aba = 'entrar' | 'cadastro';
type Etapa = 'abas' | 'completar' | 'codigo' | 'esqueci' | 'nova-senha';

// Texto exato da API para e-mail repetido no cadastro (mostra os atalhos Entrar / Esqueci minha senha).
const MSG_EMAIL_JA_CADASTRADO = 'Este e-mail já tem cadastro.';

// Texto exato da API (plano 26) para plano inexistente, inativo ou fora da vitrine: recarrega a vitrine e abre o modal.
const MSG_PLANO_INDISPONIVEL = 'Este plano não está disponível. Escolha outro plano.';

/**
 * Tela pública de acesso: abas Entrar (/sign-in) e Cadastro (/sign-up), as duas neste componente
 * (`data.aba` da rota). O cadastro tem e-mail + senha ou Google; no Google a pessoa completa
 * telefone e CPF/CNPJ na etapa "Complete seu cadastro" (sem rota própria).
 * O ID token do Google fica só nesta propriedade (memória): nunca em storage, URL ou console.
 * Plano 26: a conta nasce no plano escolhido na vitrine (`?plano=<Id>` na URL; sem ele, o plano do autocadastro),
 * mostrado no topo do Cadastro e da etapa do Google; o tipo da conta (Gratuito ou com plano) vem do plano.
 * Plano 28: em `/sign-up/fotografo` (`data.convite = 'fotografo'`) é o convite do fotógrafo: sem abas, sem vitrine e sem escolha
 * de plano; o cadastro vai sempre para o Gratuito (`PlanoId: null` + `ConviteFotografo: true`, a API resolve o plano).
 */
@Component({
    selector: 'auth-sign-in',
    templateUrl: './sign-in.component.html',
    encapsulation: ViewEncapsulation.None,
    animations: fuseAnimations,
    standalone: true,
    providers: [provideNgxMask()],
    imports: [
        QcAuthShellComponent,
        NgIf,
        FormsModule,
        ReactiveFormsModule,
        NgxMaskDirective,
        MatIconModule,
        MatProgressSpinnerModule,
        ConfirmarEmailComponent,
        NovaSenhaComponent,
        PlanoEscolhidoComponent,
    ],
})
export class AuthSignInComponent implements OnInit, OnDestroy {
    alert: { type: FuseAlertType; message: string } = { type: 'success', message: '' };
    showAlert = false;
    // Plano 27: aviso de sucesso depois da troca de plano da conta Gratuito (lido do sessionStorage uma única vez).
    avisoPlano = '';

    aba: Aba = 'entrar';
    etapa: Etapa = 'abas';
    // Plano 28: link de convite do fotógrafo (/sign-up/fotografo). Fixo na rota; não chama a vitrine nem mostra planos.
    convite = false;

    signInForm: UntypedFormGroup;
    cadastroForm: UntypedFormGroup;
    completarForm: UntypedFormGroup;
    enviado = { entrar: false, cadastro: false, completar: false };

    // E-mails de conta (plano 18): só com EmailLigado.
    emailLigado = false;
    emailDuplicado = false;
    // Etapa "codigo": a senha só existe aqui, em memória (apagada ao concluir, ao voltar e no ngOnDestroy).
    pendente: { email: string; envioFalhou: boolean; reenviarEmSegundos: number } | null = null;
    private _senha = '';
    // Etapas "esqueci" e "nova-senha".
    esqueciEmail = new FormControl('', [Validators.required, emailTolerante, Validators.maxLength(200)]);
    esqueciEnviado = false;
    emailNovaSenha = '';
    mensagemNovaSenha = '';
    private _etapaInicial: Etapa | null = null;

    // Plano do cadastro (plano 26): vale para o cadastro manual e para a etapa do Google (estado + ?plano= na URL).
    // Sem vitrine carregada (carregando ou falha), "Criar conta" e o Google do Cadastro ficam bloqueados.
    planos: VitrinePlano[] = [];
    estadoVitrine: EstadoVitrine = 'carregando';
    planoEscolhido: VitrinePlano | null = null;
    notaPlano = '';
    private _vitrinePedida = false;
    // Plano que causou o 400 "plano indisponível": escolher de novo o mesmo plano mantém o alerta.
    private _planoIndisponivelId: string | null = null;

    googleClientId: string | null = null;
    googleIndisponivel = false;
    // Envio em andamento (login/cadastro/Google): desabilita botões.
    ocupado = false;

    // Etapa "completar": e-mail vem do Google (somente leitura). O ID token só existe aqui, em memória.
    emailGoogle = '';
    private _idToken: string | null = null;
    private _dadosGoogle: { telefone: string; cpfCnpj: string } | null = null;
    private _botao?: ElementRef<HTMLElement>;
    private _botaoDesenhado?: HTMLElement;
    private _destroy$ = new Subject<void>();

    // O botão do Google existe só quando há Client ID e a etapa é a das abas.
    @ViewChild('googleBotao') set googleBotao(el: ElementRef<HTMLElement> | undefined) {
        this._botao = el;
        this.desenharGoogle();
    }

    constructor(
        private authService: AuthService,
        private google: GoogleIdentityService,
        private formBuilder: UntypedFormBuilder,
        private router: Router,
        private route: ActivatedRoute,
        private _title: Title,
        private _cdr: ChangeDetectorRef,
        private _planoService: PlanoService,
        private _dialog: MatDialog,
    ) { }

    /** O cadastro pode seguir: no convite o plano é sempre o Gratuito (a API resolve); nos demais, só com plano escolhido na vitrine. */
    get cadastroPronto(): boolean {
        return this.convite || !!this.planoEscolhido;
    }

    get tituloCartao(): string {
        if (this.etapa === 'completar')
            return 'Complete seu cadastro';
        if (this.etapa === 'codigo')
            return 'Confirme seu e-mail';
        if (this.etapa === 'esqueci')
            return 'Esqueci minha senha';
        if (this.etapa === 'nova-senha')
            return 'Crie uma nova senha';
        if (this.convite)
            return 'Criar conta grátis';
        return this.aba === 'entrar' ? 'Entrar' : 'Criar conta';
    }

    get subtituloCartao(): string {
        if (this.etapa === 'completar')
            return 'Falta pouco para criar a sua conta.';
        if (this.etapa === 'codigo')
            // Texto neutro: se o envio falhou ou deu certo, quem avisa é o próprio cartão do código (o reenvio é tratado lá)
            return `O código vai para ${this.pendente?.email ?? ''}.`;
        if (this.etapa === 'esqueci')
            return 'Informe o e-mail da sua conta para receber um código.';
        if (this.etapa === 'nova-senha')
            return `Código enviado para ${this.emailNovaSenha}.`;
        if (this.convite)
            return 'Você foi convidado para ver a escala do seu coordenador.';
        if (this.aba === 'entrar')
            return 'Acesse a agenda da sua equipe.';
        // Plano 26: o texto vem do plano escolhido (o Gratuito é a conta de fotógrafo, grátis e sem teste).
        if (!this.planoEscolhido)
            return 'Crie a sua conta no quemclica.';
        return this.planoEscolhido.Gratuito ? 'Grátis para ver as suas escalas.' : this.fraseGratis;
    }

    /** Frase abaixo de "Criar conta" (plano 26): vem do plano escolhido; vazia sem plano. */
    get fraseGratis(): string {
        if (this.convite)
            return 'Conta de fotógrafo grátis, sem cartão.';
        return this.planoEscolhido ? fraseGratisPlano(this.planoEscolhido) : '';
    }

    /** A dica do documento aparece só no Gratuito (o vínculo com a escala é pelo documento gravado pelo coordenador). */
    get planoGratuito(): boolean {
        return this.convite || this.planoEscolhido?.Gratuito === true;
    }

    /** Dica do documento do fotógrafo (planos 21 e 23): o vínculo com a escala é pelo documento gravado pelo coordenador. */
    get dicaCpfFotografo(): string {
        return this.convite
            ? 'Use o mesmo CPF ou CNPJ que o seu coordenador cadastrou para você (CPF com CPF, CNPJ com CNPJ).'
            : 'Use o mesmo CPF ou CNPJ que o coordenador grava na Equipe (CPF com CPF, CNPJ com CNPJ).';
    }

    ngOnInit(): void {
        // Título da aba do login no padrão "Página | Marca" (o mesmo do index.html); as demais telas definem o próprio título
        this._title.setTitle('Agenda Fotógrafos | QuemClica');

        this.aba = this.route.snapshot.data['aba'] === 'cadastro' ? 'cadastro' : 'entrar';
        this.convite = this.route.snapshot.data['convite'] === 'fotografo';

        // Plano 27: o modal de upgrade deixa o nome do plano no sessionStorage antes de levar ao /sign-in. Lê e APAGA a chave
        // (o aviso aparece uma vez só, nem no F5 seguinte). Só o nome do plano; qualquer outra coisa na chave é ignorada.
        this.avisoPlano = this.lerAvisoPlano();

        // Atalhos do aviso de e-mail repetido: o `state` leva só o e-mail (nunca senha nem código) e é apagado após a leitura.
        const estado = (history.state ?? {}) as { email?: string; etapa?: string };
        const emailDoEstado = typeof estado.email === 'string' ? estado.email : '';
        if (estado.email !== undefined || estado.etapa !== undefined)
            history.replaceState({}, '');
        if (emailDoEstado && estado.etapa === 'esqueci')
            this._etapaInicial = 'esqueci';

        const rememberedEmail = emailDoEstado || this.authService.rememberedEmail;

        this.signInForm = this.formBuilder.group({
            email: [rememberedEmail, [Validators.required, Validators.email]],
            password: ['', Validators.required],
            rememberMe: [!!rememberedEmail],
        });

        this.cadastroForm = this.formBuilder.group({
            nome: ['', [Validators.required, Validators.maxLength(200)]],
            email: ['', [Validators.required, emailTolerante, Validators.maxLength(200)]],
            telefone: ['', [Validators.required, telefoneValido]],
            cpfCnpj: ['', [Validators.required, GenericValidator.isValidCpfOrCnpj()]],
            senha: ['', [Validators.required, Validators.minLength(8)]],
        });

        this.completarForm = this.formBuilder.group({
            nome: ['', [Validators.required, Validators.maxLength(200)]],
            telefone: ['', [Validators.required, telefoneValido]],
            cpfCnpj: ['', [Validators.required, GenericValidator.isValidCpfOrCnpj()]],
        });

        // Plano 26: a vitrine só é buscada no Cadastro (ou quando o Google pede para completar o cadastro).
        // Plano 28: no convite do fotógrafo a vitrine nunca é chamada (o plano é o Gratuito, resolvido pela API).
        if (this.aba === 'cadastro' && !this.convite)
            this.carregarVitrine();

        // Client ID e EmailLigado vêm da API; se falhar, o Google some e o resto funciona (os dias grátis vêm do plano, plano 26).
        this.authService.ConfiguracaoLogin().pipe(takeUntil(this._destroy$)).subscribe({
            next: config => {
                this.googleClientId = config.GoogleClientId || null;
                this.emailLigado = config.EmailLigado === true;
                if (this._etapaInicial === 'esqueci' && this.emailLigado && this.etapa === 'abas')
                    this.abrirEsqueci(this.signInForm.get('email')?.value ?? '');
                this._etapaInicial = null;
                this._cdr.markForCheck();
            },
            error: () => { /* mantém o padrão: sem Google */ },
        });

        this.google.credencial$.pipe(takeUntil(this._destroy$)).subscribe(token => this.aoReceberCredencial(token));
    }

    // ----- Plano (plano 26) -----
    /**
     * Busca a vitrine (uma carga por página, compartilhada pelo PlanoService) e aplica a escolha da URL.
     * `recarregar` força uma nova busca ("Tentar de novo" e o 400 de plano indisponível); `depois` roda só se deu certo.
     */
    carregarVitrine(recarregar = false, depois?: () => void): void {
        this._vitrinePedida = true;
        this.estadoVitrine = 'carregando';
        this._cdr.markForCheck();
        this._planoService.Vitrine(recarregar).pipe(takeUntil(this._destroy$)).subscribe({
            next: lista => {
                this.planos = lista ?? [];
                this.aplicarPlanoDaUrl();
                this._cdr.markForCheck();
                if (this.estadoVitrine === 'ok')
                    depois?.();
            },
            error: () => {
                this.planos = [];
                this.planoEscolhido = null;
                this.notaPlano = '';
                this.estadoVitrine = 'erro';
                this._cdr.markForCheck();
            },
        });
    }

    /**
     * `?plano=` da vitrine vale; sem ele, o plano do autocadastro (`Padrao`); com um Id fora da vitrine, o `Padrao` com a nota.
     * Vitrine vazia (ou sem nenhum plano para mostrar) conta como falha: o cadastro fica bloqueado com "Tentar de novo".
     */
    private aplicarPlanoDaUrl(): void {
        const pedido = (this.route.snapshot.queryParamMap.get('plano') ?? '').trim().toLowerCase();
        const daUrl = pedido ? this.planos.find(p => (p.Id ?? '').toLowerCase() === pedido) : undefined;
        const padrao = this.planos.find(p => p.Padrao) ?? this.planos[0] ?? null;
        this.planoEscolhido = daUrl ?? padrao;
        this.notaPlano = pedido && !daUrl && padrao ? `Esse plano não está disponível; mostramos o ${padrao.PLA_NOME}.` : '';
        this.estadoVitrine = this.planoEscolhido ? 'ok' : 'erro';
    }

    /** Lápis "Trocar plano": abre o modal com os planos da vitrine. */
    trocarPlano(): void {
        if (this.convite || this.estadoVitrine !== 'ok' || !this.planos.length || this.ocupado)
            return;
        const data: PlanosDialogData = { planos: this.planos, selecionadoId: this.planoEscolhido?.Id ?? null };
        this._dialog.open<PlanosDialogComponent, PlanosDialogData, string>(PlanosDialogComponent, { ...PLANOS_DIALOG_CONFIG, data })
            .afterClosed().pipe(takeUntil(this._destroy$)).subscribe(id => {
                if (id)
                    this.escolherPlano(id);
            });
    }

    /** Escolha do modal: atualiza o estado e a URL (`?plano=<Id>`, sem entrar no histórico e mantendo os outros parâmetros). */
    private escolherPlano(id: string): void {
        const plano = this.planos.find(p => p.Id === id);
        if (!plano)
            return;
        this.planoEscolhido = plano;
        this.notaPlano = '';
        // Só apaga o alerta de plano indisponível quando a escolha é outro plano (o mesmo plano continuaria recusado).
        if (this.showAlert && this.alert.message === MSG_PLANO_INDISPONIVEL && id !== this._planoIndisponivelId) {
            this.showAlert = false;
            this._planoIndisponivelId = null;
        }
        this._cdr.markForCheck();
        this.router.navigate([], { relativeTo: this.route, queryParams: { plano: id }, queryParamsHandling: 'merge', replaceUrl: true });
    }

    /** 400 de plano indisponível: o alerta mostra o texto da API, a vitrine é recarregada e o modal abre para a nova escolha. */
    private tratarPlanoIndisponivel(error: any): boolean {
        if (this.convite || error?.error !== MSG_PLANO_INDISPONIVEL)
            return false;
        this._planoIndisponivelId = this.planoEscolhido?.Id ?? null;
        this.falhar(error, MSG_PLANO_INDISPONIVEL);
        this.carregarVitrine(true, () => this.trocarPlano());
        return true;
    }

    /** Plano 23: coordenador e fotógrafo usam o mesmo documento (CPF ou CNPJ), com o mesmo rótulo e a mesma máscara. */
    readonly privacidadePublicada = PRIVACIDADE_PUBLICADA;
    readonly rotuloDocumento = 'CPF/CNPJ';
    readonly mascaraDocumento = '000.000.000-00||00.000.000/0000-00';

    ngOnDestroy(): void {
        this._idToken = null;
        this._senha = '';
        this._destroy$.next();
        this._destroy$.complete();
    }

    trocarAba(aba: Aba): void {
        if (aba === this.aba || this.ocupado)
            return;
        // Preserva os query params (ex.: redirectURL) ao trocar de aba
        this.router.navigate([aba === 'cadastro' ? '/sign-up' : '/sign-in'], { queryParamsHandling: 'preserve' });
    }

    // ----- Entrar -----
    signIn(): void {
        this.enviado.entrar = true;
        if (this.signInForm.invalid || this.ocupado)
            return;

        const senha = this.signInForm.get('password')?.value ?? '';
        this.iniciar();
        this.authService.signIn(this.signInForm.value).subscribe({
            next: r => this.aposAcesso(r, this.signInForm.get('email')?.value, senha),
            error: error => this.falhar(error, 'Erro ao fazer login'),
        });
    }

    // ----- Cadastro manual -----
    cadastrar(): void {
        this.enviado.cadastro = true;
        // Sem plano (vitrine carregando ou com falha), o cadastro não segue (no convite do fotógrafo não há vitrine).
        if (this.cadastroForm.invalid || this.ocupado || !this.cadastroPronto)
            return;

        const v = this.cadastroForm.getRawValue();
        const senha = v.senha as string;
        this.iniciar();
        this.authService.Cadastrar({
            ASS_NOME: (v.nome ?? '').trim(),
            ASS_EMAIL: normalizarEmail(v.email),
            ASS_TELEFONE: this.digitos(v.telefone),
            ASS_CPF_CNPJ: this.digitos(v.cpfCnpj),
            Senha: v.senha,
            ...this.planoDoEnvio(),
        }).subscribe({
            next: r => this.aposAcesso(r, normalizarEmail(v.email), senha),
            error: error => {
                if (this.tratarPlanoIndisponivel(error))
                    return;
                // E-mail repetido: aviso com atalhos no lugar do alerta comum (CPF/CNPJ repetido segue com o alerta).
                if (error?.error === MSG_EMAIL_JA_CADASTRADO) {
                    this.ocupado = false;
                    this.emailDuplicado = true;
                    this._cdr.markForCheck();
                    return;
                }
                this.falhar(error, 'Não foi possível criar a conta.');
            },
        });
    }

    // Resposta de Login/Cadastrar: entrou ou a confirmação do e-mail está pendente (nunca abre sessão).
    private aposAcesso(r: ResultadoAcesso, email: string, senha: string): void {
        if (!r.pendente) {
            this.entrar();
            return;
        }
        this._senha = senha;
        this.signInForm.get('password')?.reset('');
        this.cadastroForm.get('senha')?.reset('');
        this.pendente = { email: r.Email || email, envioFalhou: r.EnvioFalhou, reenviarEmSegundos: r.ReenviarEmSegundos };
        this.etapa = 'codigo';
        this.ocupado = false;
        this._cdr.markForCheck();
    }

    get senhaEmMemoria(): string {
        return this._senha;
    }

    // Atalhos do aviso "Este e-mail já tem cadastro."
    irParaEntrar(): void {
        this.router.navigate(['/sign-in'], { state: { email: normalizarEmail(this.cadastroForm.get('email')?.value) }, queryParamsHandling: 'preserve' });
    }

    irParaEsqueci(): void {
        this.router.navigate(['/sign-in'], { state: { email: normalizarEmail(this.cadastroForm.get('email')?.value), etapa: 'esqueci' }, queryParamsHandling: 'preserve' });
    }

    // ----- Confirmação de e-mail, esqueci e nova senha -----
    aoConfirmarEmail(): void {
        this._senha = '';
        this.pendente = null;
        this.entrar();
    }

    entrarAposNovaSenha(): void {
        this.entrar();
    }

    atualizarEmailPendente(email: string): void {
        if (this.pendente)
            this.pendente = { ...this.pendente, email };
    }

    voltarAoLogin(): void {
        this._senha = '';
        this.pendente = null;
        this.emailNovaSenha = '';
        this.mensagemNovaSenha = '';
        this.showAlert = false;
        this.emailDuplicado = false;
        this.enviado = { entrar: false, cadastro: false, completar: false };
        this.signInForm.get('password')?.reset('');
        this.signInForm.markAsUntouched();
        this.cadastroForm.markAsUntouched();
        this.etapa = 'abas';
        if (this.aba !== 'entrar')
            this.trocarAba('entrar');
    }

    abrirEsqueci(email: string): void {
        if (!this.emailLigado)
            return;
        this.esqueciEmail.reset(normalizarEmail(email));
        this.esqueciEnviado = false;
        this.showAlert = false;
        this.etapa = 'esqueci';
        this._cdr.markForCheck();
    }

    enviarEsqueci(): void {
        this.esqueciEnviado = true;
        if (this.esqueciEmail.invalid || this.ocupado)
            return;

        const email = normalizarEmail(this.esqueciEmail.value);
        this.iniciar();
        this.authService.EsqueciSenha({ Email: email }).subscribe({
            next: r => {
                this.ocupado = false;
                this.emailNovaSenha = email;
                this.mensagemNovaSenha = r.Message ?? '';
                this.etapa = 'nova-senha';
                this._cdr.markForCheck();
            },
            error: error => this.falhar(error, 'Não foi possível enviar o código.'),
        });
    }

    erroEsqueci(): string {
        return this.esqueciEmail.hasError('required') ? 'O endereço de e-mail é obrigatório.' : 'Informe um e-mail válido.';
    }

    // ----- Google -----
    private aoReceberCredencial(token: string): void {
        if (this.ocupado || this.etapa !== 'abas')
            return;
        // No Cadastro, o Google só segue com um plano (vitrine carregada); o botão já fica bloqueado sem ele.
        if (this.aba === 'cadastro' && !this.cadastroPronto)
            return;

        this.iniciar();
        this.authService.LoginGoogle(token).subscribe({
            next: resp => {
                if (!resp.PrecisaCompletar) {
                    this.entrar();
                    return;
                }
                // Nada foi gravado: a pessoa completa os dados e o token é reenviado ao concluir.
                this._idToken = token;
                this.emailGoogle = resp.Email ?? '';
                this.completarForm.reset({ nome: resp.Nome ?? '', telefone: this._dadosGoogle?.telefone ?? '', cpfCnpj: this._dadosGoogle?.cpfCnpj ?? '' });
                this._dadosGoogle = null;
                // O plano continua o do Cadastro; vindo do Entrar, a vitrine é buscada agora (sem ?plano=, o Padrao, com o lápis).
                // Plano 28: no convite não há vitrine (plano Gratuito resolvido pela API).
                if (!this.convite && (!this._vitrinePedida || this.estadoVitrine === 'erro'))
                    this.carregarVitrine();
                this.enviado.completar = false;
                this.etapa = 'completar';
                this.ocupado = false;
                this._cdr.markForCheck();
            },
            error: error => this.falhar(error, 'Não foi possível entrar com o Google.'),
        });
    }

    concluirGoogle(): void {
        this.enviado.completar = true;
        if (this.completarForm.invalid || this.ocupado || !this._idToken || !this.cadastroPronto)
            return;

        const v = this.completarForm.getRawValue();
        this.iniciar();
        this.authService.CadastrarGoogle({
            IdToken: this._idToken,
            ASS_NOME: (v.nome ?? '').trim(),
            ASS_TELEFONE: this.digitos(v.telefone),
            ASS_CPF_CNPJ: this.digitos(v.cpfCnpj),
            ...this.planoDoEnvio(),
        }).subscribe({
            next: () => {
                this._idToken = null;
                this.entrar();
            },
            error: error => {
                // Plano fora da vitrine: o ID token continua em memória e a pessoa troca o plano na própria etapa.
                if (this.tratarPlanoIndisponivel(error))
                    return;
                // Token inválido/vencido: descarta o ID token e volta às abas (na aba em que a pessoa estava; as duas têm o
                // botão do Google), guardando telefone e CPF/CNPJ para reaproveitar quando o Google pedir para completar de novo.
                const msg = typeof error?.error === 'string' ? error.error : '';
                if (msg.includes('Não foi possível confirmar sua conta Google')) {
                    this._dadosGoogle = { telefone: v.telefone ?? '', cpfCnpj: v.cpfCnpj ?? '' };
                    this._idToken = null;
                    this.emailGoogle = '';
                    this.etapa = 'abas';
                }
                this.falhar(error, 'Não foi possível criar a conta.');
            },
        });
    }

    voltarDoGoogle(): void {
        if (this.ocupado)
            return;
        this._idToken = null;
        this.emailGoogle = '';
        this.showAlert = false;
        this.etapa = 'abas';
    }

    private desenharGoogle(): void {
        const el = this._botao?.nativeElement;
        if (!el || !this.googleClientId || el === this._botaoDesenhado)
            return;

        this._botaoDesenhado = el;
        const texto = this.aba === 'entrar' ? 'signin_with' : 'continue_with';
        this.google.desenharBotao(this.googleClientId, el, texto).then(ok => {
            this.googleIndisponivel = !ok;
            this._cdr.markForCheck();
        });
    }

    // ----- Erros em campo -----
    mostrarErro(form: UntypedFormGroup, campo: string, chave: 'entrar' | 'cadastro' | 'completar'): boolean {
        const c = form.get(campo);
        return !!c && c.invalid && (c.touched || this.enviado[chave]);
    }

    erro(form: UntypedFormGroup, campo: string): string {
        const e = form.get(campo)?.errors;
        if (!e) { return ''; }
        if (e['required']) { return 'Campo obrigatório.'; }
        if (e['email']) { return 'Informe um e-mail válido.'; }
        if (e['minlength']) { return `Mínimo de ${e['minlength'].requiredLength} caracteres.`; }
        if (e['maxlength']) { return `Máximo de ${e['maxlength'].requiredLength} caracteres.`; }
        if (e['telefone']) { return 'Telefone inválido (informe DDD + número).'; }
        if (e['cpfOrCnpjNotValid']) { return 'CPF/CNPJ inválido.'; }
        if (e['mask']) {
            if (campo === 'telefone') { return 'Telefone incompleto (DDD + número).'; }
            return 'CPF/CNPJ incompleto.';
        }
        return 'Valor inválido.';
    }

    // ----- Auxiliares -----
    /** Plano do envio: no convite do fotógrafo (plano 28) `PlanoId: null` + `ConviteFotografo: true`; nos demais, o plano escolhido (a flag não é enviada). */
    private planoDoEnvio(): { PlanoId: string | null; ConviteFotografo?: boolean } {
        return this.convite ? { PlanoId: null, ConviteFotografo: true } : { PlanoId: this.planoEscolhido?.Id ?? null };
    }

    /** Convite: "Já tenho conta. Entrar" leva ao login. */
    irParaLogin(): void {
        if (this.ocupado)
            return;
        this.router.navigate(['/sign-in'], { queryParamsHandling: 'preserve' });
    }

    private iniciar(): void {
        this.ocupado = true;
        this.avisoPlano = '';
        this.showAlert = false;
        this.emailDuplicado = false;
    }

    private entrar(): void {
        const redirectURL = this.route.snapshot.queryParamMap.get('redirectURL');
        this.router.navigateByUrl(redirectURL || this.authService.getRotaInicial());
    }

    private falhar(error: any, padrao: string): void {
        this.ocupado = false;
        this.alert = { type: 'error', message: (typeof error?.error === 'string' && error.error) || padrao };
        this.showAlert = true;
        this._cdr.markForCheck();
    }

    private lerAvisoPlano(): string {
        try {
            const nome = (sessionStorage.getItem(CHAVE_PLANO_ALTERADO) ?? '').trim();
            const bloqueado = sessionStorage.getItem(CHAVE_PLANO_BLOQUEADO) === '1';
            sessionStorage.removeItem(CHAVE_PLANO_ALTERADO);
            sessionStorage.removeItem(CHAVE_PLANO_BLOQUEADO);
            if (!nome) {
                return '';
            }
            return `Plano alterado para ${nome}. ${bloqueado ? 'Entre de novo e assine em Minha assinatura.' : 'Entre de novo para usar o novo plano.'}`;
        } catch {
            return '';
        }
    }

    private digitos(valor: string | null | undefined): string {
        return (valor ?? '').replace(/\D/g, '');
    }
}
