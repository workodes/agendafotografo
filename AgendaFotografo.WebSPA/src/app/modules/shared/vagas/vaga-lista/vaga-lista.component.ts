import { BreakpointObserver } from '@angular/cdk/layout';
import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { FuseConfirmationService } from '@fuse/services/confirmation';
import { Subject, filter, takeUntil } from 'rxjs';
import { AuthService } from 'app/core/auth/auth.service';
import { VagaItem } from 'app/models/DTOs/responses/VagaItem';
import { StatusCandidatura, STATUS_CANDIDATURA_COR, STATUS_CANDIDATURA_ROTULO_CANDIDATO } from 'app/models/enums/StatusCandidatura';
import { VagaService } from 'app/services/vaga.service';
import {
    CABECALHO_SEMANA, DiaDaGrade, gradeDoMes, mesAnterior, mesAtual, mesDaData, mesSeguinte, mesValido, nomeDoMes,
} from 'app/utils/calendario';
import { diaSemana, formatarData, formatarDiaMes, formatarHora, hojeIso, parseDataIso } from 'app/utils/data-evento';
import { localCidade } from 'app/utils/local-evento';
import { mensagemErro } from 'app/utils/mensagem-erro';

type Visao = 'lista' | 'calendario';
type Quais = 'todas' | 'minhas';

interface Celula { dia: DiaDaGrade; itens: VagaItem[]; rotulo: string; }
interface GrupoDia { data: string; titulo: string; itens: VagaItem[]; }

// Data, hora (sem hora por último), nome.
function comparar(a: VagaItem, b: VagaItem): number {
    return a.EVE_DATA.localeCompare(b.EVE_DATA)
        || (a.EVE_HORA ?? '99:99:99').localeCompare(b.EVE_HORA ?? '99:99:99')
        || a.EVE_NOME.localeCompare(b.EVE_NOME, 'pt-BR')
        || a.EventoId.localeCompare(b.EventoId);
}

/**
 * Aba Vagas (plano 25), no padrão da Agenda: Lista (agrupada por dia) e Calendário (pílulas e painel do dia), navegação por mês
 * (?mes=&visao=&dia=). A API devolve todas as vagas de hoje em diante; o mês é filtrado aqui. Serve o Fotografo e o Assinante.
 * "Escalado" leva ao detalhe da escala.
 */
@Component({
    standalone: true,
    selector: 'vaga-lista',
    templateUrl: './vaga-lista.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    imports: [
        CommonModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatProgressSpinnerModule, MatSelectModule,
    ],
})
export class VagaListaComponent implements OnInit, OnDestroy {
    // ---- Estado da query string (?mes=&visao=&dia=) ----
    mes = mesAtual();
    dia: string | null = null;

    // ---- Dados ----
    vagas: VagaItem[] = [];
    celulas: Celula[] = [];
    grupos: GrupoDia[] = [];
    equipes: string[] = [];
    // Filtros (só na tela).
    equipe = '';
    quais: Quais = 'todas';
    loading = true;
    erroCarga = false;

    readonly aguardando = StatusCandidatura.Aguardando;
    readonly rotulo = STATUS_CANDIDATURA_ROTULO_CANDIDATO;
    readonly cor = STATUS_CANDIDATURA_COR;
    readonly cabecalho = CABECALHO_SEMANA;
    readonly formatarHora = formatarHora;
    readonly localCidade = localCidade;
    hoje = hojeIso();

    private _ocupadas = new Set<string>();
    private _visaoQuery: Visao | null = null;
    private _ehMd = false;
    private _diaQuery: string | null = null;
    private _rolar = true;
    private _carregado = false;
    @ViewChild('rolagem') private _rolagem?: ElementRef<HTMLElement>;
    private _destroy$ = new Subject<void>();

    constructor(
        private _service: VagaService,
        private _auth: AuthService,
        private _route: ActivatedRoute,
        private _router: Router,
        private _confirmacao: FuseConfirmationService,
        private _snackBar: MatSnackBar,
        private _title: Title,
        private _cdr: ChangeDetectorRef,
        private _breakpoint: BreakpointObserver,
    ) { }

    private get _prefixo(): string {
        return '/' + (this._auth.getUserRole() ?? '').toLowerCase();
    }

    // Sem ?visao= vale Lista abaixo de md e Calendário a partir de md.
    get visao(): Visao {
        return this._visaoQuery ?? (this._ehMd ? 'calendario' : 'lista');
    }

    get nomeMes(): string { return nomeDoMes(this.mes); }
    get ehMesAtual(): boolean { return this.mes === mesAtual(); }

    get mensagemVazia(): string {
        const mes = nomeDoMes(this.mes, false).split(' ')[0];
        return this.quais === 'minhas' || this.equipe ? `Nenhuma vaga com esses filtros em ${mes}.` : `Nenhuma vaga em ${mes}.`;
    }

    get itensDoDiaSelecionado(): VagaItem[] {
        return this.dia ? this.celulas.find(c => c.dia.data === this.dia)?.itens ?? [] : [];
    }

    get tituloDia(): string {
        return this.dia ? `${this.diaSemanaMaiuscula(this.dia)}, ${formatarData(this.dia)}` : '';
    }

    get semVagas(): boolean {
        return this.vagas.length === 0;
    }

    ngOnInit(): void {
        this._title.setTitle('Vagas');

        this._breakpoint.observe('(min-width: 960px)').pipe(takeUntil(this._destroy$)).subscribe(r => {
            this._ehMd = r.matches;
            this._cdr.markForCheck();
        });
        this._ehMd = this._breakpoint.isMatched('(min-width: 960px)');

        this._route.queryParamMap.pipe(takeUntil(this._destroy$)).subscribe(q => {
            const mesAntes = this.mes;
            this.lerQuery(q);
            if (this.mes !== mesAntes && this._rolagem) {
                this._rolagem.nativeElement.scrollTop = 0;
                this._rolar = this.visao === 'lista';
            }
            this.montar();
            this.rolarParaDia();
            this._cdr.markForCheck();
        });

        this.carregar();
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
    }

    // Carga única (a API devolve tudo de hoje em diante); o mês é filtrado no SPA.
    carregar(): void {
        this.loading = true;
        this.erroCarga = false;
        this._service.Listar().pipe(takeUntil(this._destroy$)).subscribe({
            next: vagas => {
                this.aplicar(vagas);
                this.loading = false;
                this._carregado = true;
                this.rolarParaDia();
                this._cdr.markForCheck();
            },
            error: () => {
                this.loading = false;
                this.erroCarga = true;
                this._cdr.markForCheck();
            },
        });
    }

    // ---- Navegação (query string) ----

    private navegar(params: Record<string, string | null>, replaceUrl = false): void {
        this._router.navigate([], { relativeTo: this._route, queryParams: params, queryParamsHandling: 'merge', replaceUrl });
    }

    irMesAnterior(): void { this.navegar({ mes: mesAnterior(this.mes), dia: null }); }
    irMesSeguinte(): void { this.navegar({ mes: mesSeguinte(this.mes), dia: null }); }
    irParaHoje(): void { this.navegar({ mes: mesAtual(), dia: null }); }

    mudarVisao(v: Visao): void {
        if (v !== this.visao) {
            this._rolar = v === 'lista';
            this.navegar({ visao: v });
        }
    }

    selecionarDia(c: Celula): void {
        if (c.dia.foraDoMes) {
            this.navegar({ mes: mesDaData(c.dia.data), dia: c.dia.data });
        } else {
            this.navegar({ dia: c.dia.data }, true);
        }
    }

    // ---- Filtros ----

    mudarEquipe(e: string): void {
        this.equipe = e;
        this.montar();
        this._cdr.markForCheck();
    }

    mudarQuais(q: Quais): void {
        this.quais = q;
        this.montar();
        this._cdr.markForCheck();
    }

    // ---- Apresentação ----

    trackCelula = (_: number, c: Celula) => c.dia.data;
    trackGrupo = (_: number, g: GrupoDia) => g.data;
    trackVaga = (_: number, v: VagaItem) => v.EventoId;

    // Pílula do calendário (md+): sem candidatura = laranja de destaque; Aguardando âmbar; Aprovado/Escalado verde; Não selecionado cinza.
    pilula(v: VagaItem): string {
        if (v.Escalado || v.MinhaCandidatura === StatusCandidatura.Aprovada) { return 'bg-green-100 text-green-900'; }
        if (v.MinhaCandidatura === StatusCandidatura.Aguardando) { return 'bg-amber-100 text-amber-900'; }
        if (v.MinhaCandidatura === StatusCandidatura.Recusada) { return 'bg-gray-200 text-gray-600'; }
        return 'bg-primary-100 text-primary-900';
    }

    ponto(v: VagaItem): string {
        if (v.Escalado || v.MinhaCandidatura === StatusCandidatura.Aprovada) { return 'bg-green-500'; }
        if (v.MinhaCandidatura === StatusCandidatura.Aguardando) { return 'bg-amber-500'; }
        if (v.MinhaCandidatura === StatusCandidatura.Recusada) { return 'bg-gray-400'; }
        return 'bg-primary-500';
    }

    ocupada(v: VagaItem): boolean {
        return this._ocupadas.has(v.EventoId);
    }

    prazo(v: VagaItem): string {
        return v.EVE_CANDIDATURA_PRAZO ? formatarData(v.EVE_CANDIDATURA_PRAZO) : '';
    }

    // Escalado vai para o detalhe da escala; os demais, para o detalhe da vaga.
    abrir(v: VagaItem, event?: Event): void {
        event?.stopPropagation();
        this._router.navigate([this._prefixo, v.Escalado ? 'escalas' : 'vagas', v.EventoId]);
    }

    candidatar(v: VagaItem, event: Event): void {
        event.stopPropagation();
        if (this.ocupada(v)) {
            return;
        }
        this._ocupadas.add(v.EventoId);
        this._service.Candidatar(v.EventoId).subscribe({
            next: resp => {
                this._ocupadas.delete(v.EventoId);
                this._snackBar.open(resp?.Message || 'Candidatura enviada com sucesso', 'X', { duration: 4000 });
                this.recarregarSilencioso();
            },
            error: error => {
                this._ocupadas.delete(v.EventoId);
                this._snackBar.open(mensagemErro(error, 'Não foi possível enviar a candidatura.'), 'X', { duration: 6000 });
                this.recarregarSilencioso();
            },
        });
    }

    desistir(v: VagaItem, event: Event): void {
        event.stopPropagation();
        if (this.ocupada(v)) {
            return;
        }
        this._confirmacao.open({
            title: 'Desistir da candidatura',
            message: `Cancelar a sua candidatura para "${v.EVE_NOME}"?`,
            icon: { show: true, name: 'heroicons_outline:hand-raised', color: 'warn' },
            actions: { cancel: { label: 'Voltar' }, confirm: { label: 'Desistir', color: 'warn' } },
            dismissible: true,
        }).afterClosed().pipe(filter(r => r === 'confirmed')).subscribe(() => {
            this._ocupadas.add(v.EventoId);
            this._service.Desistir(v.EventoId).subscribe({
                next: resp => {
                    this._ocupadas.delete(v.EventoId);
                    this._snackBar.open(resp?.Message || 'Candidatura cancelada com sucesso', 'X', { duration: 4000 });
                    this.recarregarSilencioso();
                },
                error: error => {
                    this._ocupadas.delete(v.EventoId);
                    this._snackBar.open(mensagemErro(error, 'Não foi possível cancelar a candidatura.'), 'X', { duration: 6000 });
                    this.recarregarSilencioso();
                },
            });
        });
    }

    // ---- Internos ----

    private diaSemanaMaiuscula(iso: string): string {
        const s = diaSemana(iso);
        return s ? s.charAt(0).toUpperCase() + s.slice(1) : '';
    }

    private lerQuery(q: ParamMap): void {
        this.hoje = hojeIso();
        const mes = q.get('mes');
        this.mes = mesValido(mes) ? mes! : mesAtual();
        const v = q.get('visao');
        this._visaoQuery = v === 'lista' || v === 'calendario' ? v : null;
        const dia = q.get('dia');
        if (parseDataIso(dia) && mesDaData(dia) === this.mes) {
            this.dia = dia!.substring(0, 10);
            this._diaQuery = this.dia;
        } else {
            this._diaQuery = null;
            this.dia = mesDaData(this.hoje) === this.mes ? this.hoje : null;
        }
    }

    private aplicar(vagas: VagaItem[]): void {
        this.vagas = [...(vagas ?? [])].sort(comparar);
        this.equipes = [...new Set(this.vagas.map(v => v.CoordenadorNome))].sort((a, b) => a.localeCompare(b, 'pt-BR'));
        if (this.equipe && !this.equipes.includes(this.equipe)) {
            this.equipe = '';
        }
        this.montar();
    }

    private filtradas(): VagaItem[] {
        return this.vagas.filter(v =>
            (!this.equipe || v.CoordenadorNome === this.equipe)
            && (this.quais === 'todas' || v.Escalado || v.MinhaCandidatura != null));
    }

    // Distribui as vagas pelos dias da grade e monta os grupos da Lista (só os dias do mês com vagas).
    private montar(): void {
        const porDia = new Map<string, VagaItem[]>();
        for (const v of this.filtradas()) {
            const d = v.EVE_DATA.substring(0, 10);
            const lista = porDia.get(d);
            if (lista) { lista.push(v); } else { porDia.set(d, [v]); }
        }
        this.celulas = gradeDoMes(this.mes).map(dia => {
            const itens = porDia.get(dia.data) ?? [];
            const nomeMes = nomeDoMes(mesDaData(dia.data), false).split(' ')[0];
            const qtd = itens.length === 0 ? 'sem vagas' : itens.length === 1 ? '1 vaga' : `${itens.length} vagas`;
            return { dia, itens, rotulo: `${dia.numero} de ${nomeMes}, ${qtd}` };
        });
        this.grupos = this.celulas
            .filter(c => !c.dia.foraDoMes && c.itens.length > 0)
            .map(c => ({
                data: c.dia.data,
                titulo: `${this.diaSemanaMaiuscula(c.dia.data)}, ${formatarDiaMes(c.dia.data)}`,
                itens: c.itens,
            }));
    }

    // Relê a lista sem trocar a tela por spinner (a resposta de Candidatar/Desistir não traz o item).
    private recarregarSilencioso(): void {
        this._service.Listar().pipe(takeUntil(this._destroy$)).subscribe({
            next: vagas => { this.aplicar(vagas); this._cdr.markForCheck(); },
            error: () => { /* mantém a lista na tela */ },
        });
        this._cdr.markForCheck();
    }

    // Na Lista, rola até o dia da query ou, sem ele, até hoje (ou o próximo dia com vagas) no mês atual.
    private rolarParaDia(): void {
        if (!this._rolar || this.loading || !this._carregado || this.visao !== 'lista') {
            return;
        }
        const referencia = this._diaQuery ?? (this.ehMesAtual ? hojeIso() : null);
        const alvo = referencia ? this.grupos.find(g => g.data >= referencia) : null;
        if (!alvo) {
            return;
        }
        this._rolar = false;
        setTimeout(() => {
            const area = this._rolagem?.nativeElement;
            const secao = document.getElementById('dia-' + alvo.data);
            if (area && secao) {
                area.scrollTop += secao.getBoundingClientRect().top - area.getBoundingClientRect().top;
            }
        });
    }
}
