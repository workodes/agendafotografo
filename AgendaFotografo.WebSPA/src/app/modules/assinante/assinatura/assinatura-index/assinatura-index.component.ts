import { CommonModule } from '@angular/common';
import { Component, ElementRef, HostListener, OnDestroy, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router } from '@angular/router';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { Subscription } from 'rxjs';
import { AssinarModel } from 'app/models/DTOs/requests/AssinarModel';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { AuthService } from 'app/core/auth/auth.service';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { AssinaturaService } from 'app/services/assinatura.service';
import { desenharAbaPagamento, prepararLogo } from 'app/utils/aba-pagamento';
import { avisoPrimeiraCobranca, estadoAssinatura, EstadoAssinatura, linkPagamentoSeguro, precisaSuporte, ResumoPagamento, resumoPagamento, textoErroAssinatura } from 'app/utils/assinatura';
import { rodandoComoApp } from 'app/layout/common/instalar-app/instalar-app.component';
import { GenericValidator } from 'app/utils/GenericValidator';
import { formatarMoeda } from 'app/utils/moeda';

// Só espaços vale como vazio (a API trata assim).
function obrigatorio(control: AbstractControl): ValidationErrors | null {
    return String(control.value ?? '').trim() ? null : { required: true };
}

function digitosEntre(minimo: number, maximo: number) {
    return (control: AbstractControl): ValidationErrors | null => {
        const n = String(control.value ?? '').replace(/\D/g, '').length;
        return n === 0 || (n >= minimo && n <= maximo) ? null : { digitos: true };
    };
}

const apenasDigitos = (v: string | null | undefined): string | null => (v ?? '').replace(/\D/g, '') || null;
const texto = (v: string | null | undefined): string | null => (v ?? '').trim() || null;

// Conferência automática enquanto a pessoa paga na outra aba. A API aceita 10 chamadas por minuto (Assinar + Conferir).
const VIGIA_INTERVALO_MS = 15_000;
const VIGIA_RAPIDA_MS = 5 * 60_000;
// Depois da fase rápida, uma conferência por minuto, até o prazo da página de pagamento (60 min).
const VIGIA_LENTA_MS = 60_000;
const VIGIA_DURACAO_MS = 60 * 60_000;
// Falhas seguidas até mostrar o erro na espera.
const FALHAS_PARA_AVISAR = 3;
const CONFERENCIA_MINIMO_MS = 5_000;

type Retorno = 'sucesso' | 'cancelado' | 'expirado';
type Campo = keyof AssinarModel;
/** Uma coisa por vez: o plano, os dados que faltam e a espera do pagamento. */
type Passo = 'resumo' | 'dados' | 'espera';

// Minha assinatura (planos 32 a 34): leva à página de pagamento do Asaas, confere a volta e mostra a situação do pagamento, sempre a que a API informou.
// Telefone e endereço ficam só no formulário (em memória): nada vai para URL, storage ou console.
@Component({
    standalone: true,
    selector: 'assinatura-index',
    templateUrl: './assinatura-index.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    providers: [provideNgxMask()],
    imports: [
        CommonModule, ReactiveFormsModule, NgxMaskDirective,
        MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, PaginaCabecalhoComponent,
    ],
})
export class AssinaturaIndexComponent implements OnInit, OnDestroy {
    readonly formatarMoeda = formatarMoeda;
    // Tudo começa desabilitado (fora da validação): `aplicar` habilita só o que a tela mostra.
    readonly form = this._fb.group({
        ASS_CPF_CNPJ: [{ value: '', disabled: true }, [Validators.required, GenericValidator.isValidCpfOrCnpj()]],
        Telefone: [{ value: '', disabled: true }, [obrigatorio, digitosEntre(10, 11)]],
        Cep: [{ value: '', disabled: true }, [obrigatorio, digitosEntre(8, 8)]],
        Endereco: [{ value: '', disabled: true }, [obrigatorio, Validators.maxLength(200)]],
        Numero: [{ value: '', disabled: true }, [obrigatorio, Validators.maxLength(10)]],
        Complemento: [{ value: '', disabled: true }, [Validators.maxLength(100)]],
        Bairro: [{ value: '', disabled: true }, [obrigatorio, Validators.maxLength(100)]],
    });

    situacao?: SituacaoAssinatura;
    estado?: EstadoAssinatura;
    /** Só com assinatura Ativa ou Atrasada. */
    pagamento?: ResumoPagamento;
    passo: Passo = 'resumo';
    carregando = false;
    enviando = false;
    erroCarga = '';
    erro = '';
    /** Como a pessoa voltou do Asaas (lido uma vez da URL). */
    retorno: Retorno | null = null;
    /** Voltou do Asaas com o pagamento feito: a espera é pela confirmação, não pelo pagamento. */
    voltouPago = false;
    /** Só o suporte resolve: some o botão e fica a mensagem da API. */
    pendencia = false;

    /** Plano 35: a conta esteve bloqueada com esta tela aberta (para oferecer "Entrar no sistema" quando liberar). */
    private _esteveBloqueada = false;
    private _consulta?: Subscription;
    private _envio?: Subscription;
    private _silenciosa?: Subscription;
    /** Aba do pagamento, só até receber o link. */
    private _aba: Window | null = null;
    private _vigia?: ReturnType<typeof setInterval>;
    private _vigiaDesde = 0;
    private _falhas = 0;
    private _ultimaConferencia = 0;

    constructor(
        private _fb: FormBuilder,
        private _service: AssinaturaService,
        private _title: Title,
        private _route: ActivatedRoute,
        private _router: Router,
        private _elemento: ElementRef<HTMLElement>,
        private _planoModulo: PlanoModuloService,
        private _auth: AuthService,
    ) { }

    /** Plano 35: sem teste e sem pagamento. Esta é a tela de bloqueio. */
    get bloqueado(): boolean {
        const agora = this._planoModulo.acessoBloqueado();
        this._esteveBloqueada ||= agora;
        return agora;
    }

    /** Plano 35: estava bloqueada e o pagamento liberou. */
    get liberado(): boolean {
        return !this.bloqueado && this._esteveBloqueada;
    }

    get individual(): boolean {
        return this._planoModulo.Individual();
    }

    /** O cartão de atraso já manda falar com o suporte. */
    get orientaSuporte(): boolean {
        return !!this.pagamento && !this.pagamento.textos.includes('Fale com o suporte.');
    }

    entrar(): void {
        this._router.navigateByUrl(this._auth.getRotaInicial());
    }

    /** Quando é a primeira cobrança. */
    get aviso(): string {
        return avisoPrimeiraCobranca(this.situacao?.PrimeiraCobranca ?? null, this.cobrancaHoje);
    }

    get cobrancaHoje(): boolean {
        return !!this.situacao?.CobrancaHoje;
    }

    /** Hoje o Asaas só confirma o cartão, mas a página dele fala em pagar. */
    get soConfirmaCartao(): boolean {
        return !!this.situacao?.PrimeiraCobranca && !this.situacao.CobrancaHoje;
    }

    /** Falta algum dado para abrir o pagamento. */
    get faltamDados(): boolean {
        return this.pedeContato || this.form.controls.ASS_CPF_CNPJ.enabled;
    }

    get pedeContato(): boolean {
        return this.form.controls.Cep.enabled || this.form.controls.Telefone.enabled;
    }

    ngOnInit(): void {
        this._title.setTitle('Minha assinatura');
        void prepararLogo();
        this.lerRetorno();
        this.voltouPago = this.retorno === 'sucesso';
        this._esteveBloqueada = this._planoModulo.acessoBloqueado();
        this.carregar();
    }

    ngOnDestroy(): void {
        this.cancelarRequisicoes();
        this.pararVigia();
    }

    // Voltou da aba do pagamento: confere sem precisar clicar.
    @HostListener('window:focus')
    @HostListener('document:visibilitychange')
    aoVoltarParaAba(): void {
        if (document.hidden) {
            return;
        }
        this.conferirEmSilencio();
        if (this.passo === 'espera') {
            this.vigiar();
        }
    }

    // Voltar pelo botão do navegador pode restaurar a página congelada (bfcache), com o botão ainda em "Aguarde".
    @HostListener('window:pageshow', ['$event'])
    aoMostrarPagina(evento: PageTransitionEvent): void {
        if (!evento.persisted) {
            return;
        }
        this.cancelarRequisicoes();
        this.enviando = false;
        this.erro = '';
        this.passo = 'resumo';
        this.carregar();
    }

    carregar(): void {
        this.carregando = true;
        this.erroCarga = '';
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.limparRetornoDaUrl();
                this.aplicar(situacao);
                this.carregando = false;
                if (this.voltouPago && (this.estado === 'nova' || this.estado === 'aguardando')) {
                    this.esperar();
                }
                this.conferirEmSilencio();
            },
            error: error => {
                this.erroCarga = textoErroAssinatura(error, 'Não foi possível carregar sua assinatura.');
                this.carregando = false;
            },
        });
    }

    /** Botão do resumo: pede os dados que faltam ou vai direto ao pagamento. */
    continuar(): void {
        if (this.enviando) {
            return;
        }
        this.erro = '';
        this.retorno = null;
        if (this.faltamDados) {
            this.irPara('dados');
        } else {
            this.assinar();
        }
    }

    voltar(): void {
        this.erro = '';
        this.irPara('resumo');
    }

    /** Abre a página de pagamento (a mesma, se ainda valer). */
    assinar(): void {
        // Enter num campo também passa por aqui: não envia duas vezes.
        if (this.enviando || (this.estado !== 'nova' && this.estado !== 'aguardando')) {
            return;
        }
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            this._elemento.nativeElement.querySelector<HTMLElement>('input.ng-invalid')?.focus();
            return;
        }

        this._silenciosa?.unsubscribe();
        this.enviando = true;
        this.erro = '';
        this.voltouPago = false;
        this.retorno = null;
        this.abrirAba();
        this._envio = this._service.Assinar(this.montarModelo()).subscribe({
            next: resposta => {
                const link = linkPagamentoSeguro(resposta?.Link);
                if (!link) {
                    this.fecharAba();
                    this.erro = 'Não foi possível abrir a página de pagamento. Tente de novo em alguns minutos.';
                    this.enviando = false;
                    return;
                }
                const aba = this._aba;
                this._aba = null;
                if (!aba) {
                    // Navegador bloqueou a aba (ou app instalado): mesma aba. Os botões seguem desativados até a página trocar.
                    window.location.assign(link);
                    return;
                }
                if (!aba.closed) {
                    aba.location.replace(link);
                }
                this.esperar();
                this.reconsultar();
            },
            error: error => {
                this.fecharAba();
                this.pendencia = false;
                this.erro = textoErroAssinatura(error, 'Não foi possível abrir o pagamento agora. Tente de novo em alguns minutos.');
                if (precisaSuporte(this.erro)) {
                    this.pendencia = true;
                    this.passo = 'resumo';
                }
                if (this.passo === 'espera') {
                    this.passo = 'resumo';
                }
                if (error?.status === 400) {
                    this.reconsultar(true);
                } else {
                    this.enviando = false;
                }
            },
        });
    }

    mensagemCampo(campo: Campo): string {
        const e = this.form.controls[campo].errors;
        if (!e) {
            return '';
        }
        switch (campo) {
            case 'ASS_CPF_CNPJ':
                return e['required'] ? 'Informe o CPF ou CNPJ para continuar.' : e['mask'] ? 'CPF/CNPJ incompleto.' : 'CPF/CNPJ inválido.';
            case 'Telefone':
                return e['required'] ? 'Informe o telefone com DDD.' : 'Telefone inválido (informe DDD + número).';
            case 'Cep':
                return e['required'] ? 'Informe o CEP.' : 'CEP inválido.';
            case 'Endereco':
                return e['required'] ? 'Informe o endereço.' : 'O endereço deve ter no máximo 200 caracteres.';
            case 'Numero':
                return e['required'] ? 'Informe o número (ou S/N).' : 'O número deve ter no máximo 10 caracteres.';
            case 'Complemento':
                return 'O complemento deve ter no máximo 100 caracteres.';
            case 'Bairro':
                return e['required'] ? 'Informe o bairro.' : 'O bairro deve ter no máximo 100 caracteres.';
        }
    }

    // A aba abre vazia já no clique: aberta só depois da resposta da API, o navegador a bloquearia.
    private abrirAba(): void {
        this._aba = rodandoComoApp() ? null : window.open('', '_blank');
        if (this._aba) {
            this._aba.opener = null;
            desenharAbaPagamento(this._aba, this.situacao?.PlanoNome ?? '', `${formatarMoeda(this.situacao?.PlanoValor ?? 0)} por mês`);
        }
    }

    private fecharAba(): void {
        this._aba?.close();
        this._aba = null;
    }

    // O botão clicado some na troca de passo: o foco vai para o título do novo passo.
    private irPara(passo: Passo): void {
        this.passo = passo;
        setTimeout(() => this._elemento.nativeElement.querySelector<HTMLElement>('[data-foco]')?.focus());
    }

    private esperar(): void {
        this.irPara('espera');
        this._falhas = 0;
        this.vigiar();
    }

    private vigiar(): void {
        this._vigiaDesde = Date.now();
        this._vigia ??= setInterval(() => {
            const passou = Date.now() - this._vigiaDesde;
            if (this.passo !== 'espera') {
                this.pararVigia();
            } else if (passou > VIGIA_DURACAO_MS) {
                this.pararVigia();
                this.voltouPago = false;
                this.passo = 'resumo';
                this.aplicar(this.situacao!);
            } else if (!document.hidden && (passou <= VIGIA_RAPIDA_MS || Date.now() - this._ultimaConferencia >= VIGIA_LENTA_MS)) {
                this.conferirEmSilencio();
            }
        }, VIGIA_INTERVALO_MS);
    }

    private pararVigia(): void {
        clearInterval(this._vigia);
        this._vigia = undefined;
    }

    // Confere no Asaas sem travar a tela. Na espera, o erro só aparece depois de algumas falhas seguidas.
    private conferirEmSilencio(): void {
        // Também com a conta indisponível: o Admin pode ter mudado o plano ou o prazo com o pagamento aberto.
        // Pagamento em confirmação: confere ao abrir e ao voltar para a aba, sem repetição automática.
        // Plano 35: bloqueado com assinatura vigente: confere ao abrir e ao voltar para a aba.
        const falta = this.situacao?.Status === StatusAssinatura.Aguardando || this.passo === 'espera'
            || this.situacao?.Pagamento === SituacaoPagamento.EmConfirmacao || (this.bloqueado && !!this.pagamento);
        if (this.enviando || this.carregando || !falta || Date.now() - this._ultimaConferencia < CONFERENCIA_MINIMO_MS) {
            return;
        }
        this._ultimaConferencia = Date.now();
        this._silenciosa?.unsubscribe();
        this._silenciosa = this._service.Conferir().subscribe({
            next: situacao => {
                this._falhas = 0;
                this.erro = this.passo === 'espera' || this.pendencia ? '' : this.erro;
                this.pendencia = false;
                this.aplicar(situacao, true);
            },
            error: error => {
                const texto = textoErroAssinatura(error, '');
                if (precisaSuporte(texto)) {
                    this.pendencia = true;
                    this.passo = 'resumo';
                    this.erro = texto;
                    return;
                }
                this._falhas++;
                if (this.passo === 'espera' && this._falhas >= FALHAS_PARA_AVISAR) {
                    this.erro = 'Não foi possível conferir agora. Vamos continuar tentando.';
                }
            },
        });
    }

    // Só vai o que está habilitado (na tela); o resto é nulo.
    private montarModelo(): AssinarModel {
        const v = this.form.value;
        return {
            ASS_CPF_CNPJ: apenasDigitos(v.ASS_CPF_CNPJ),
            Telefone: apenasDigitos(v.Telefone),
            Cep: apenasDigitos(v.Cep),
            Endereco: texto(v.Endereco),
            Numero: texto(v.Numero),
            Complemento: texto(v.Complemento),
            Bairro: texto(v.Bairro),
        };
    }

    // O `retorno` só diz o que conferir e que mensagem mostrar. Sai da URL só depois da primeira resposta: se a sessão cair
    // antes, ele volta com o login.
    private lerRetorno(): void {
        const valor = this._route.snapshot.queryParamMap.get('retorno');
        if (valor === null) {
            return;
        }
        this.retorno = valor === 'sucesso' || valor === 'cancelado' || valor === 'expirado' ? valor : null;
    }

    private limparRetornoDaUrl(): void {
        if (!this._route.snapshot.queryParamMap.has('retorno')) {
            return;
        }
        this._router.navigate([], {
            relativeTo: this._route,
            queryParams: { retorno: null },
            queryParamsHandling: 'merge',
            replaceUrl: true,
        });
    }

    // Depois de um 400 a situação pode ter mudado (ex.: passou a precisar do endereço). O que foi digitado fica no formulário,
    // a mensagem continua e os botões seguem desativados até a resposta.
    private reconsultar(depoisDeErro = false): void {
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.aplicar(situacao);
                this.enviando = false;
                if (depoisDeErro && this.faltamDados && !this.pendencia) {
                    this.passo = 'dados';
                }
            },
            error: () => (this.enviando = false),
        });
    }

    // Plano 35: o acesso mudou (ou há aviso e a conferência trouxe novidade): recarrega módulos, menu e faixa, sem novo login.
    private atualizarAcesso(situacao: SituacaoAssinatura, conferida: boolean): void {
        const mudou = (situacao.AcessoBloqueado === true) !== this._planoModulo.acessoBloqueado();
        if (mudou || (conferida && this._planoModulo.acessoAviso() !== null)) {
            this._planoModulo.Carregar().subscribe();
        }
    }

    private aplicar(situacao: SituacaoAssinatura, conferida = false): void {
        this.atualizarAcesso(situacao, conferida);
        this.situacao = situacao;
        this.estado = estadoAssinatura(situacao);
        this.pagamento = this.estado === 'ativa' || this.estado === 'atrasada' ? resumoPagamento(situacao) : undefined;
        // Acabou de pagar, mas a conta deixou de ser assinável: espera a confirmação em vez de dizer que não há cobrança.
        if (this.voltouPago && this.estado === 'indisponivel' && situacao.Status === StatusAssinatura.Aguardando) {
            this.estado = 'aguardando';
        }

        // Já tem assinatura (ou não pode assinar): nada mais a pedir nem a esperar.
        if (this.estado !== 'nova' && this.estado !== 'aguardando') {
            this.passo = 'resumo';
            this.retorno = null;
            this.voltouPago = false;
            if (this.estado === 'ativa') {
                this.erro = '';
                this.pendencia = false;
            }
        }

        const comFormulario = this.estado === 'nova' || this.estado === 'aguardando';
        const endereco = comFormulario && situacao.PrecisaEndereco;
        this.habilitar('ASS_CPF_CNPJ', comFormulario && situacao.PrecisaDocumento);
        // Aguardando sem precisar de outro pagamento: não pede telefone nem endereço.
        this.habilitar('Telefone', comFormulario && situacao.PrecisaTelefone && (this.estado === 'nova' || endereco));
        for (const campo of ['Cep', 'Endereco', 'Numero', 'Complemento', 'Bairro'] as const) {
            this.habilitar(campo, endereco);
        }
    }

    // Desabilitar não apaga o valor digitado.
    private habilitar(campo: Campo, sim: boolean): void {
        const controle = this.form.controls[campo];
        if (sim && controle.disabled) {
            controle.enable();
        } else if (!sim && controle.enabled) {
            controle.disable();
        }
    }

    private cancelarRequisicoes(): void {
        this._consulta?.unsubscribe();
        this._envio?.unsubscribe();
        this._silenciosa?.unsubscribe();
        this.fecharAba();
    }
}
