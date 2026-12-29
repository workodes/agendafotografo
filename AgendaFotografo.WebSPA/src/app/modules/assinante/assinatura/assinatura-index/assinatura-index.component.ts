import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, HostListener, OnDestroy, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { FuseConfirmationService } from '@fuse/services/confirmation';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router } from '@angular/router';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { finalize, Observable, Subscription } from 'rxjs';
import { PRIVACIDADE_PUBLICADA } from 'app/core/constants/Contato';
import { LinkSuporteComponent } from 'app/modules/shared/components/link-suporte/link-suporte.component';
import { AssinarModel } from 'app/models/DTOs/requests/AssinarModel';
import { AssinarResponse } from 'app/models/DTOs/responses/AssinarResponse';
import { CobrancaHistoricoItem } from 'app/models/DTOs/responses/CobrancaHistoricoItem';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { AuthService } from 'app/core/auth/auth.service';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { SituacaoPagamento } from 'app/models/enums/SituacaoPagamento';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { AssinaturaService } from 'app/services/assinatura.service';
import { desenharAbaPagamento, prepararLogo } from 'app/utils/aba-pagamento';
import { avisoPrimeiraCobranca, estadoAssinatura, EstadoAssinatura, linkPagamentoSeguro, mencionaSuporte, mensagemCancelamento, precisaSuporte, ResumoPagamento, resumoPagamento, seloCobranca, textoErroAssinatura } from 'app/utils/assinatura';
import { formatarData } from 'app/utils/data-evento';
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

// Conferência automática enquanto a pessoa paga na outra aba. A API aceita 10 chamadas por minuto por conta, somando Assinar,
// Conferir, Cancelar, Trocar cartão, Fatura e Histórico. Só a repetição gasta até 3 por minuto; voltar o foco para a aba também
// confere (no mínimo 10 s entre duas), o que chega a 6 e ainda sobra para os botões.
const VIGIA_INTERVALO_MS = 20_000;
const VIGIA_RAPIDA_MS = 5 * 60_000;
// Depois da fase rápida, uma conferência por minuto, até o prazo da página de pagamento (60 min).
const VIGIA_LENTA_MS = 60_000;
const VIGIA_DURACAO_MS = 60 * 60_000;
// Falhas seguidas até mostrar o erro na espera.
const FALHAS_PARA_AVISAR = 3;
const CONFERENCIA_MINIMO_MS = 10_000;
// Confirmação mais rápida que isto é o segundo clique de um clique duplo (no celular o botão do diálogo pode abrir sob o dedo).
const CONFIRMACAO_MINIMA_MS = 500;
// Depois de um 429, a conferência automática para por um minuto.
const PAUSA_LIMITE_MS = 60_000;
// Texto exato da API (`Assinaturas.MsgTrocaJaFeita`): não é erro para a pessoa.
const MSG_TROCA_JA_FEITA = 'Seu cartão já foi trocado.';
// Texto exato da API: a fatura foi pedida, mas a conta já está em dia.
const MSG_PAGAMENTO_JA_CONFIRMADO = 'Seu pagamento já foi confirmado.';
// Texto exato da API (`Assinaturas.MsgSemFatura`).
const MSG_SEM_FATURA = 'Não há fatura para pagar. Para voltar, assine de novo.';
const MSG_HA_FATURA = 'Há uma fatura para pagar. Use Pagar fatura.';

type Retorno = 'sucesso' | 'cancelado' | 'expirado';
type Campo = keyof AssinarModel;
/** Uma coisa por vez: o plano, os dados que faltam e a espera do pagamento. */
type Passo = 'resumo' | 'dados' | 'espera';
/** Ação em andamento sobre a assinatura (plano 36): desativa todos os botões. */
type Acao = 'cancelar' | 'trocar' | 'fatura';

// Minha assinatura (planos 32 a 36): leva às páginas do Asaas (assinar, trocar cartão, pagar fatura), cancela, mostra o histórico,
// confere a volta e mostra a situação do pagamento, sempre a que a API informou.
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
        LinkSuporteComponent,
    ],
})
export class AssinaturaIndexComponent implements OnInit, OnDestroy {
    readonly formatarMoeda = formatarMoeda;
    readonly formatarData = formatarData;
    readonly seloCobranca = seloCobranca;
    readonly mencionaSuporte = mencionaSuporte;
    readonly privacidadePublicada = PRIVACIDADE_PUBLICADA;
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
    /** Plano 36. */
    acao: Acao | null = null;
    /** Espera com assinatura vigente: fatura aberta nesta tela ou troca de cartão em andamento. */
    vigiando: 'fatura' | 'troca' | null = null;
    /** A API disse que não há fatura: o caminho passa a ser "Voltar a assinar". */
    semFatura = false;
    /** Formulário de "Voltar a assinar" aberto (assinatura ainda em atraso). */
    voltando = false;
    /** A volta abriu o pagamento: a assinatura anterior já foi encerrada. */
    encerrouAnterior = false;
    private _voltaAbertaEm = 0;
    /** O erro na tela veio do pedido da fatura: só vale enquanto a assinatura está em atraso. */
    private _erroDaFatura = false;
    /** Aviso que não é erro (cartão já trocado, pagamento já confirmado). */
    info = '';
    historicoAberto = false;
    historico: CobrancaHistoricoItem[] | null = null;
    erroHistorico = '';

    private _confirmando = false;
    /** Voltou do Asaas com sucesso (se houver troca aberta, é a troca que está sendo confirmada). */
    private _voltouComSucesso = false;
    private _historico?: Subscription;
    /** Situação de quando o histórico foi pedido: só pede de novo quando ela muda. */
    private _historicoDe = '';
    /** Plano 37: acesso que a tela já conhece, para notar mudança vinda de fora (402, menu, outra tela). */
    private _acesso = '';
    private _sincronizandoAcesso = false;
    private _mudancaDeAcesso?: Subscription;
    private _recarga?: Subscription;
    private _pausaAte = 0;
    /** A espera da troca passou do prazo: não recomeça sozinha. */
    private _trocaDesistida = false;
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
    private _ultimaLeituraAcesso = 0;

    constructor(
        private _fb: FormBuilder,
        private _service: AssinaturaService,
        private _title: Title,
        private _route: ActivatedRoute,
        private _router: Router,
        private _elemento: ElementRef<HTMLElement>,
        private _planoModulo: PlanoModuloService,
        private _auth: AuthService,
        private _confirmacao: FuseConfirmationService,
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

    /** Só em dia: em atraso há a fatura (ou "Voltar a assinar"), e o cartão de atraso já diz o que fazer. */
    get orientaSuporte(): boolean {
        return this.estado === 'ativa';
    }

    get ocupado(): boolean {
        return this.enviando || this.acao !== null;
    }

    get canceladaVisivel(): boolean {
        return !!this.situacao?.Cancelada && !this.pagamento && this.passo === 'resumo';
    }

    get temHistorico(): boolean {
        return !!this.pagamento || this.canceladaVisivel;
    }

    /** Voltou do Asaas sem concluir a troca do cartão. */
    get trocaNaoConcluida(): boolean {
        return !!this.pagamento && (this.retorno === 'cancelado' || this.retorno === 'expirado');
    }

    get trocaVisivel(): boolean {
        return this.estado === 'ativa' && !!this.situacao?.TrocaEmAndamento;
    }

    get confirmandoTroca(): boolean {
        return this._voltouComSucesso && this.trocaVisivel;
    }

    get trocarVisivel(): boolean {
        return this.estado === 'ativa' && !!this.situacao?.PodeTrocarCartao && !this.situacao.TrocaEmAndamento;
    }

    /** Perto da cobrança a troca não abre: a tela informa a data. */
    get trocarDepois(): string {
        const s = this.situacao;
        const perto = this.estado === 'ativa' && s?.PodeTrocarCartao === false && !s.TrocaEmAndamento
            && s.Pagamento !== SituacaoPagamento.EmConfirmacao;
        return perto ? formatarData(s!.ProximaCobranca) : '';
    }

    get faturaVisivel(): boolean {
        return this.estado === 'atrasada' && !!this.situacao?.PodePagarFatura && !this.semFatura;
    }

    /** Ajuste 1 do plano 36: em atraso sem fatura que possa ser paga, um passo só cancela a antiga e abre o pagamento. */
    get voltarVisivel(): boolean {
        return this.estado === 'atrasada' && !this.pendencia && (this.semFatura || this.situacao?.PodePagarFatura === false)
            && this.temAssinaturaNova;
    }

    // Sem preço atual (conta "Sem prazo" ou plano que não pode ser assinado) a API recusaria a volta.
    private get temAssinaturaNova(): boolean {
        return this.situacao?.PrecoAtual !== null && this.situacao?.PrecoAtual !== undefined;
    }

    /** Sem volta possível, o erro da fatura não manda assinar de novo. */
    get erroExibido(): string {
        return this.erro === MSG_SEM_FATURA && !this.temAssinaturaNova ? 'Não há fatura para pagar.' : this.erro;
    }

    // Numa assinatura vigente, `PlanoValor` e `PrimeiraCobranca` são os contratados: os da nova vêm em campos próprios.
    get voltaPlano(): string {
        return this.situacao?.PlanoAtualNome ?? this.situacao?.PlanoNome ?? '';
    }

    get voltaPreco(): string {
        return `${formatarMoeda(this.situacao?.PrecoAtual ?? 0)} por mês`;
    }

    get voltaAviso(): string {
        return avisoPrimeiraCobranca(this.situacao?.PrimeiraCobrancaAoVoltar ?? null, !!this.situacao?.CobrancaHojeAoVoltar);
    }

    get voltaSoConfirmaCartao(): boolean {
        return !!this.situacao?.PrimeiraCobrancaAoVoltar && !this.situacao.CobrancaHojeAoVoltar;
    }

    private get esperando(): boolean {
        return this.passo === 'espera' || this.vigiando !== null;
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

    get formularioVisivel(): boolean {
        return this.passo === 'dados' && (this.voltando || this.estado === 'nova' || this.estado === 'aguardando');
    }

    get pedeContato(): boolean {
        return this.form.controls.Cep.enabled || this.form.controls.Telefone.enabled;
    }

    ngOnInit(): void {
        this._title.setTitle('Minha assinatura');
        void prepararLogo();
        this.lerRetorno();
        this.voltouPago = this.retorno === 'sucesso';
        this._voltouComSucesso = this.voltouPago;
        this._esteveBloqueada = this._planoModulo.acessoBloqueado();
        this._acesso = this.chaveDoAcesso();
        this._mudancaDeAcesso = this._planoModulo.alterado$.subscribe(() => this.aoMudarAcesso());
        this.carregar();
    }

    ngOnDestroy(): void {
        this._mudancaDeAcesso?.unsubscribe();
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
        const ultima = this._ultimaConferencia;
        this.conferirEmSilencio();
        if (this._ultimaConferencia === ultima) {
            this.relerAcesso();
        }
        if (this.esperando) {
            this.vigiar();
        }
    }

    // Plano 37: bloqueada e sem nada a conferir no Asaas, o Admin pode ter liberado a conta (prazo novo). Só relê o acesso: se ele
    // mudou, `aoMudarAcesso` relê a situação.
    private relerAcesso(): void {
        if (!this.bloqueado || this.ocupado || this.carregando || Date.now() - this._ultimaLeituraAcesso < CONFERENCIA_MINIMO_MS) {
            return;
        }
        this._ultimaLeituraAcesso = Date.now();
        this._planoModulo.Carregar().subscribe();
    }

    // Voltar pelo botão do navegador pode restaurar a página congelada (bfcache), com o botão ainda em "Aguarde".
    @HostListener('window:pageshow', ['$event'])
    aoMostrarPagina(evento: PageTransitionEvent): void {
        if (!evento.persisted) {
            return;
        }
        this.cancelarRequisicoes();
        this.enviando = false;
        this.acao = null;
        this.erro = '';
        this.voltando = false;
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
        if (this.voltando) {
            this.voltando = false;
            this.aplicar(this.situacao!);
        }
        this.irPara('resumo');
    }

    /** Ajuste 1: abre o formulário, com o aviso de que a assinatura anterior é encerrada. Ainda não envia nada. */
    iniciarVolta(): void {
        if (this.ocupado) {
            return;
        }
        this.erro = '';
        this.info = '';
        this.retorno = null;
        this.voltando = true;
        this._voltaAbertaEm = Date.now();
        this.aplicar(this.situacao!);
        this.irPara('dados');
    }

    /** Abre a página de pagamento (a mesma, se ainda valer). Em "Voltar a assinar", a API encerra a antiga antes. */
    assinar(): void {
        const volta = this.voltando;
        // Enter num campo também passa por aqui: não envia duas vezes.
        if (this.enviando || (!volta && this.estado !== 'nova' && this.estado !== 'aguardando')) {
            return;
        }
        // O segundo toque de um clique duplo cairia no botão do formulário recém-aberto, sem a pessoa ler o aviso.
        if (volta && Date.now() - this._voltaAbertaEm < CONFIRMACAO_MINIMA_MS) {
            return;
        }
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            this._elemento.nativeElement.querySelector<HTMLElement>('input.ng-invalid')?.focus();
            return;
        }

        this._silenciosa?.unsubscribe();
        this._recarga?.unsubscribe();
        this.enviando = true;
        this.erro = '';
        this.voltouPago = false;
        this.info = '';
        this.retorno = null;
        this._erroDaFatura = false;
        this.abrirAba(volta ? 'Preparando seu pagamento' : undefined);
        const pedido = volta ? this._service.VoltarAAssinar(this.montarModelo()) : this._service.Assinar(this.montarModelo());
        this._envio = pedido.subscribe({
            next: resposta => {
                const link = linkPagamentoSeguro(resposta?.Link);
                if (!link) {
                    this.fecharAba();
                    this.erro = 'Não foi possível abrir a página de pagamento. Tente de novo em alguns minutos.';
                    this.enviando = false;
                    if (volta) {
                        this.recarregarDepoisDaVolta();
                    }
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
                if (volta) {
                    // A resposta com o link quer dizer que a antiga já foi encerrada: a tela passa direto para a espera.
                    this.voltando = false;
                    this.encerrouAnterior = true;
                    this.semFatura = false;
                    this.vigiando = null;
                    this.pagamento = undefined;
                    this.estado = 'aguardando';
                }
                this.esperar();
                this.reconsultar();
            },
            error: error => {
                this.fecharAba();
                if (volta) {
                    this.tratarErroDaVolta(error);
                    return;
                }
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

    // Qualquer erro: a antiga pode já ter sido encerrada, então a situação é lida de novo.
    private tratarErroDaVolta(error: HttpErrorResponse): void {
        const texto = textoErroAssinatura(error, 'Não foi possível abrir o pagamento agora. Tente de novo em alguns minutos.');
        this.pendencia = precisaSuporte(texto);
        if (texto === MSG_PAGAMENTO_JA_CONFIRMADO) {
            this.info = texto;
        } else {
            this.erro = texto;
        }
        const haFatura = texto === MSG_HA_FATURA;
        if (haFatura) {
            this.semFatura = false;
            this._erroDaFatura = true;
        }
        if (this.pendencia || haFatura || texto === MSG_PAGAMENTO_JA_CONFIRMADO) {
            this.voltando = false;
            this.passo = 'resumo';
        }
        this.recarregarDepoisDaVolta();
    }

    private recarregarDepoisDaVolta(): void {
        this.enviando = true;
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.enviando = false;
                this.aplicar(situacao);
            },
            error: () => (this.enviando = false),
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

    /** Plano 36: confirma e cancela. Só diz "cancelada" quando a API responde com a situação (nunca por conta própria). */
    cancelar(): void {
        if (this.ocupado || this._confirmando) {
            return;
        }
        this._confirmando = true;
        const abertoEm = Date.now();
        this._confirmacao.open({
            title: 'Cancelar a assinatura?',
            message: mensagemCancelamento(this.situacao?.UsaAte, this.bloqueado, this.situacao?.PagoAte),
            icon: { show: true, name: 'heroicons_outline:exclamation-triangle', color: 'warn' },
            actions: {
                confirm: { show: true, label: 'Cancelar assinatura', color: 'warn' },
                cancel: { show: true, label: 'Manter' },
            },
            dismissible: true,
        }).afterClosed().subscribe(resposta => {
            this._confirmando = false;
            if (resposta === 'confirmed' && !this.ocupado && Date.now() - abertoEm >= CONFIRMACAO_MINIMA_MS) {
                this.confirmarCancelamento();
            }
        });
    }

    trocarCartao(): void {
        this._trocaDesistida = false;
        this._voltouComSucesso = false;
        this.abrirPagina('trocar', 'Preparando a troca do cartão', () => this._service.TrocarCartao(),
            'Não foi possível abrir a troca do cartão agora. Tente de novo em alguns minutos.');
    }

    pagarFatura(): void {
        this.abrirPagina('fatura', 'Preparando sua fatura', () => this._service.Fatura(),
            'Não foi possível abrir a fatura agora. Tente de novo em alguns minutos.');
    }

    /** O histórico é lido do Asaas a cada abertura, só no clique. */
    abrirHistorico(): void {
        this.historicoAberto = true;
        this.historico = null;
        this.pedirHistorico();
    }

    private pedirHistorico(): void {
        this.erroHistorico = '';
        this._historicoDe = this.chaveDoHistorico();
        this._historico?.unsubscribe();
        this._historico = this._service.Historico().subscribe({
            next: lista => (this.historico = lista ?? []),
            error: error => {
                if (error?.status === 429) {
                    this._pausaAte = Date.now() + PAUSA_LIMITE_MS;
                }
                this.erroHistorico = textoErroAssinatura(error, 'Não foi possível carregar os pagamentos agora. Tente de novo em alguns minutos.');
            },
        });
    }

    private chaveDoHistorico(): string {
        const s = this.situacao;
        return [s?.Status, s?.Pagamento, s?.PagoAte, s?.ProximaCobranca, s?.PrimeiraCobranca, s?.Cancelada].join('|');
    }

    // Plano 37: histórico aberto acompanha a situação. Uma consulta por mudança (conta no limite de 10 por minuto); a lista
    // anterior fica na tela até a nova chegar e, se falhar, aparece o "Tentar de novo".
    private atualizarHistorico(): void {
        if (this.historicoAberto && this.temHistorico && this.chaveDoHistorico() !== this._historicoDe && Date.now() >= this._pausaAte) {
            this.pedirHistorico();
        }
    }

    fecharHistorico(): void {
        this._historico?.unsubscribe();
        this.historicoAberto = false;
    }

    private confirmarCancelamento(): void {
        this.iniciarAcao('cancelar');
        this._envio = this._service.Cancelar().subscribe({
            next: situacao => {
                this.acao = null;
                this.vigiando = null;
                this.retorno = null;
                this.semFatura = false;
                this.pendencia = false;
                this.fecharHistorico();
                this.aplicar(situacao, true);
                setTimeout(() => this._elemento.nativeElement.querySelector<HTMLElement>('[data-foco]')?.focus());
            },
            error: error => {
                // Sem a resposta, nada é afirmado: a situação é lida de novo.
                this.erro = textoErroAssinatura(error,
                    'Não recebemos a resposta do cancelamento. Confira a situação acima e, se precisar, tente de novo.');
                this.recarregarSituacao();
            },
        });
    }

    // Trocar cartão e pagar fatura: a aba abre no clique e recebe o link depois.
    private abrirPagina(acao: Acao, titulo: string, pedir: () => Observable<AssinarResponse>, padrao: string): void {
        if (this.ocupado) {
            return;
        }
        this.iniciarAcao(acao);
        this.retorno = null;
        this.abrirAba(titulo);
        this._envio = pedir().subscribe({
            next: resposta => {
                const link = linkPagamentoSeguro(resposta?.Link);
                if (!link) {
                    this.fecharAba();
                    this.erro = padrao;
                    this.acao = null;
                    return;
                }
                const aba = this._aba;
                this._aba = null;
                if (!aba) {
                    window.location.assign(link);
                    return;
                }
                if (!aba.closed) {
                    aba.location.replace(link);
                }
                // A primeira conferência automática espera o intervalo mínimo.
                this._ultimaConferencia = Date.now();
                if (acao === 'fatura') {
                    this.vigiando = 'fatura';
                    this.vigiar();
                    this.acao = null;
                } else {
                    this.recarregarSituacao();
                }
            },
            error: error => {
                this.fecharAba();
                const texto = textoErroAssinatura(error, padrao);
                if (texto === MSG_TROCA_JA_FEITA || texto === MSG_PAGAMENTO_JA_CONFIRMADO) {
                    this.info = texto;
                } else {
                    this.erro = texto;
                    this._erroDaFatura = acao === 'fatura';
                }
                this.semFatura = texto === MSG_SEM_FATURA;
                this.recarregarSituacao();
            },
        });
    }

    private iniciarAcao(acao: Acao): void {
        this._silenciosa?.unsubscribe();
        this._consulta?.unsubscribe();
        this._recarga?.unsubscribe();
        this.acao = acao;
        this.erro = '';
        this.info = '';
        this._erroDaFatura = false;
    }

    // Lê a situação (não conta no limite) sem tirar a tela do lugar; os botões voltam depois da resposta.
    private recarregarSituacao(): void {
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.acao = null;
                this.aplicar(situacao);
            },
            error: () => (this.acao = null),
        });
    }

    // A aba abre vazia já no clique: aberta só depois da resposta da API, o navegador a bloquearia.
    private abrirAba(titulo?: string): void {
        this._aba = rodandoComoApp() ? null : window.open('', '_blank');
        if (this._aba) {
            this._aba.opener = null;
            const plano = this.voltando ? this.voltaPlano : this.situacao?.PlanoNome ?? '';
            const valor = this.voltando ? this.voltaPreco : `${formatarMoeda(this.situacao?.PlanoValor ?? 0)} por mês`;
            desenharAbaPagamento(this._aba, plano, valor, titulo);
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
            if (!this.esperando) {
                this.pararVigia();
            } else if (passou > VIGIA_DURACAO_MS) {
                this.pararVigia();
                this._trocaDesistida = this.vigiando === 'troca';
                this.vigiando = null;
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
            || this.situacao?.Pagamento === SituacaoPagamento.EmConfirmacao || (this.bloqueado && !!this.pagamento)
            // Em atraso, bloqueada ou não: a fatura pode ter sido paga fora desta tela.
            || this.situacao?.Status === StatusAssinatura.Atrasada
            // Plano 36: fatura aberta ou troca de cartão em andamento.
            || this.vigiando !== null || !!this.situacao?.TrocaEmAndamento;
        if (this.ocupado || this.carregando || !falta || Date.now() < this._pausaAte
            || Date.now() - this._ultimaConferencia < CONFERENCIA_MINIMO_MS) {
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
                if (error?.status === 429) {
                    this._pausaAte = Date.now() + PAUSA_LIMITE_MS;
                }
                const texto = textoErroAssinatura(error, '');
                if (precisaSuporte(texto)) {
                    this.pendencia = true;
                    this.voltando = false;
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
            // A mudança que esta própria carga causar não faz a situação ser lida de novo.
            this._sincronizandoAcesso = true;
            this._planoModulo.Carregar().pipe(finalize(() => (this._sincronizandoAcesso = false))).subscribe();
        }
    }

    private chaveDoAcesso(): string {
        return [this._planoModulo.acessoBloqueado(), this._planoModulo.acessoAviso(), this._planoModulo.acessoAte()].join('|');
    }

    // Plano 37: o acesso mudou por fora desta tela. Lê só a situação (não conta no limite) e não recarrega o acesso em
    // resposta: sem isso, duas fontes em desacordo ficariam se chamando.
    private aoMudarAcesso(): void {
        const chave = this.chaveDoAcesso();
        if (chave === this._acesso) {
            return;
        }
        this._acesso = chave;
        // Com uma ação em andamento, é ela que relê a situação.
        if (this._sincronizandoAcesso || !this.situacao || this.carregando || this.ocupado) {
            return;
        }
        this._silenciosa?.unsubscribe();
        this._recarga?.unsubscribe();
        this._recarga = this._service.Situacao().subscribe({
            next: situacao => this.aplicar(situacao, false, false),
            error: () => { },
        });
    }

    private aplicar(situacao: SituacaoAssinatura, conferida = false, sincronizarAcesso = true): void {
        if (sincronizarAcesso) {
            this.atualizarAcesso(situacao, conferida);
        }
        const semAssinatura = this.estado === 'nova' || this.estado === 'aguardando';
        this.situacao = situacao;
        this.estado = estadoAssinatura(situacao);
        this.pagamento = this.estado === 'ativa' || this.estado === 'atrasada' ? resumoPagamento(situacao) : undefined;
        // Acabou de pagar, mas a conta deixou de ser assinável: espera a confirmação em vez de dizer que não há cobrança.
        if (this.voltouPago && this.estado === 'indisponivel' && situacao.Status === StatusAssinatura.Aguardando) {
            this.estado = 'aguardando';
        }

        // "Voltar a assinar" só continua aberto enquanto a assinatura segue em atraso.
        if (this.voltando && !this.voltarVisivel) {
            this.voltando = false;
            this.passo = 'resumo';
        }

        // Já tem assinatura (ou não pode assinar): nada mais a pedir nem a esperar.
        if (this.estado !== 'nova' && this.estado !== 'aguardando') {
            if (!this.voltando) {
                this.passo = 'resumo';
            }
            // Plano 36: com assinatura vigente, "cancelado" e "expirado" falam da troca do cartão (não do primeiro pagamento,
            // que acabou de ser confirmado nesta tela).
            if (!this.pagamento || semAssinatura || this.retorno === 'sucesso') {
                this.retorno = null;
            }
            this.voltouPago = false;
            if (this.estado === 'ativa') {
                // Só quando acabou de virar assinatura: o erro de um pedido (cancelar, trocar) continua na tela.
                if (semAssinatura) {
                    this.erro = '';
                }
                this.pendencia = false;
            }
        }

        this.acompanharEsperaVigente();

        const comFormulario = this.estado === 'nova' || this.estado === 'aguardando' || this.voltando;
        // Ao voltar a assinar o Checkout é sempre novo: o endereço é sempre pedido.
        const endereco = comFormulario && (situacao.PrecisaEndereco || this.voltando);
        this.habilitar('ASS_CPF_CNPJ', comFormulario && situacao.PrecisaDocumento);
        // Aguardando sem precisar de outro pagamento: não pede telefone nem endereço.
        this.habilitar('Telefone', comFormulario && situacao.PrecisaTelefone && (this.estado === 'nova' || endereco));
        for (const campo of ['Cep', 'Endereco', 'Numero', 'Complemento', 'Bairro'] as const) {
            this.habilitar(campo, endereco);
        }
        this.atualizarHistorico();
    }

    // Plano 36: a espera da troca dura enquanto `TrocaEmAndamento`; a da fatura, enquanto a assinatura está atrasada.
    private acompanharEsperaVigente(): void {
        if (this.estado !== 'atrasada') {
            this.semFatura = false;
            // Nunca "Pagamento confirmado" junto de um erro antigo de fatura ("para voltar, assine de novo").
            if (this._erroDaFatura) {
                this.erro = '';
                this._erroDaFatura = false;
            }
        }
        if (this.trocaVisivel && !this._trocaDesistida) {
            if (this.vigiando !== 'troca') {
                this.vigiando = 'troca';
                this.vigiar();
            }
        } else if (this.vigiando === 'troca' || (this.vigiando === 'fatura' && this.estado !== 'atrasada')) {
            this.vigiando = null;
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
        this._historico?.unsubscribe();
        this._recarga?.unsubscribe();
        this.fecharAba();
    }
}
