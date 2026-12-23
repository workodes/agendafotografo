import { CommonModule } from '@angular/common';
import { AfterViewInit, ChangeDetectorRef, Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatDrawer, MatSidenavModule } from '@angular/material/sidenav';
import { MatTableDataSource, MatTableModule } from '@angular/material/table';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, NavigationEnd, Router, RouterModule } from '@angular/router';
import { Subject, Subscription, debounceTime, distinctUntilChanged, filter, merge, takeUntil } from 'rxjs';
import { AtividadeListItem } from 'app/models/DTOs/responses/AtividadeListItem';
import { AtividadeResumo } from 'app/models/DTOs/responses/AtividadeResumo';
import { SITUACAO_USO, SITUACAO_USO_COR, SITUACAO_USO_ROTULO, SituacaoUso } from 'app/models/enums/SituacaoUso';
import { TIPO_ATIVIDADE_ROTULO } from 'app/models/enums/TipoAtividade';
import { TIPO_CONTA_USO, TIPO_CONTA_USO_COR, TIPO_CONTA_USO_ROTULO, TipoContaUso } from 'app/models/enums/TipoContaUso';
import { PaginatedResponse } from 'app/models/PaginatedResponse';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { FecharComEscDirective } from 'app/modules/shared/directives/fechar-com-esc.directive';
import { AtividadeService } from 'app/services/atividade.service';
import { configPaginator } from 'app/utils/config-paginator';
import { formatarData, hojeIso } from 'app/utils/data-evento';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { abrirRota } from 'app/utils/navegar';
import { diasDesde, textoCandidatura, textoHa } from 'app/utils/uso-conta';
import { UsoGraficoSemanasComponent } from '../uso-grafico-semanas/uso-grafico-semanas.component';

/** Um cartão do topo (um por tipo de conta), já calculado a partir do Resumo. */
interface CartaoUso {
    tipo: number;
    titulo: string;
    total: number;
    /** Coordenadores e Fotógrafos pagos. */
    usando?: number;
    esfriando?: number;
    paradas?: number;
    com30?: number;
    /** Gratuitos. */
    candidataram30?: number;
}

type Ativo = 'true' | 'false' | 'todos';

// Uso das contas (Admin, plano 29): cartões por tipo, gráfico das últimas 8 semanas e lista paginada com selo de situação.
// Só leitura. Mede apenas o que a conta fez (criou/editou); nada de login nem de financeiro.
@Component({
    standalone: true,
    selector: 'uso-index',
    templateUrl: './uso-index.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    providers: [
        {
            provide: MatPaginatorIntl,
            useFactory: () => {
                const intl = new MatPaginatorIntl();
                configPaginator(intl);
                return intl;
            },
        },
    ],
    imports: [
        CommonModule, RouterModule, ReactiveFormsModule,
        MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatPaginatorModule,
        MatProgressSpinnerModule, MatSelectModule, MatSidenavModule, MatTableModule,
        FecharComEscDirective, PaginaCabecalhoComponent, UsoGraficoSemanasComponent,
    ],
})
export class UsoIndexComponent implements OnInit, AfterViewInit, OnDestroy {
    @ViewChild('detailsDrawer') detailsDrawer?: MatDrawer;
    @ViewChild('listaTopo') listaTopo?: ElementRef<HTMLElement>;

    dataSource = new MatTableDataSource<AtividadeListItem>([]);
    // Abaixo de md some o Tipo, as ações e os dias; abaixo de lg some o Cadastro; abaixo de sm sobram Conta e Situação (CSS).
    displayedColumns: string[] = ['Conta', 'Tipo', 'Cadastro', 'UltimaAcao', 'Acoes30Dias', 'DiasComAcao30', 'Situacao'];

    resumo?: AtividadeResumo;
    cartoes: CartaoUso[] = [];

    readonly tipos = TIPO_CONTA_USO;
    readonly situacoes = SITUACAO_USO;
    readonly tipoRotulo = TIPO_CONTA_USO_ROTULO;
    readonly tipoCor = TIPO_CONTA_USO_COR;
    readonly situacaoRotulo = SITUACAO_USO_ROTULO;
    readonly situacaoCor = SITUACAO_USO_COR;
    readonly atividadeRotulo = TIPO_ATIVIDADE_ROTULO;
    readonly tipoCoordenador = TipoContaUso.Coordenador;
    readonly tipoFotografoPago = TipoContaUso.FotografoPago;
    readonly tipoGratuito = TipoContaUso.Gratuito;
    readonly situacaoUsando = SituacaoUso.Usando;
    readonly situacaoEsfriando = SituacaoUso.Esfriando;
    readonly situacaoParado = SituacaoUso.Parado;
    readonly formatarData = formatarData;

    hoje = hojeIso();
    page = 0;
    pageSize = 25;
    totalCount = 0;
    loading = false;
    erro = false;

    busca = new FormControl('');
    tipo = new FormControl<number | null>(null);
    situacao = new FormControl<number | null>(null);
    // Abre em "Ativos" (contas bloqueadas ficam fora, como nos cartões e no gráfico).
    ativo = new FormControl<Ativo>('true');

    private _requisicao?: Subscription;
    private _destroy$ = new Subject<void>();

    constructor(
        private _route: ActivatedRoute,
        private _router: Router,
        private _service: AtividadeService,
        private _cdr: ChangeDetectorRef,
        private _title: Title,
    ) { }

    ngOnInit(): void {
        this._title.setTitle('Uso das contas');
        const dados = this._route.snapshot.data['data'];
        this.resumo = dados?.resumo as AtividadeResumo | undefined;
        this.montarCartoes();
        const inicial = dados?.lista as PaginatedResponse<AtividadeListItem> | undefined;
        if (inicial) {
            this.aplicar(inicial);
        }

        this.busca.valueChanges.pipe(
            debounceTime(600), distinctUntilChanged(), takeUntil(this._destroy$),
        ).subscribe(() => {
            this.page = 0;
            this.carregar();
        });

        merge(this.tipo.valueChanges, this.situacao.valueChanges, this.ativo.valueChanges)
            .pipe(takeUntil(this._destroy$))
            .subscribe(() => {
                this.page = 0;
                this.carregar();
            });

        // Abre/fecha a ficha conforme a rota filha
        this._router.events
            .pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), takeUntil(this._destroy$))
            .subscribe(() => this.sincronizarFicha());
    }

    // Navegação direta/F5: o drawer só existe depois da view; sincroniza com a rota filha atual.
    ngAfterViewInit(): void {
        setTimeout(() => this.sincronizarFicha());
    }

    ngOnDestroy(): void {
        this._requisicao?.unsubscribe();
        this._destroy$.next();
        this._destroy$.complete();
    }

    carregar(): void {
        this.loading = true;
        this.erro = false;
        this._cdr.markForCheck();
        this._requisicao?.unsubscribe();
        this._requisicao = this._service
            .GetAllPaginated({
                page: this.page + 1,
                pageSize: this.pageSize,
                busca: (this.busca.value ?? '').trim(),
                tipo: this.tipo.value,
                situacao: this.situacao.value,
                ativo: this.ativo.value,
            })
            .subscribe({
                next: resp => {
                    this.aplicar(resp);
                    this.loading = false;
                    this._cdr.markForCheck();
                },
                error: error => {
                    this.loading = false;
                    this.erro = true;
                    this.textoErro = mensagemErro(error, 'Não foi possível carregar as contas.');
                    this._cdr.markForCheck();
                },
            });
    }

    textoErro = 'Não foi possível carregar as contas.';

    get filtrosAtivos(): boolean {
        return !!this.tipo.value || !!this.situacao.value || this.ativo.value !== 'true' || !!(this.busca.value ?? '').trim();
    }

    /** Cartão ou botão do cartão: filtra a lista (só contas ativas, como nos números) e leva até ela. */
    filtrar(tipo: number, situacao: number | null): void {
        this.tipo.setValue(tipo, { emitEvent: false });
        this.situacao.setValue(situacao, { emitEvent: false });
        this.ativo.setValue('true', { emitEvent: false });
        this.page = 0;
        this.carregar();
        setTimeout(() => this.listaTopo?.nativeElement.scrollIntoView({ block: 'start' }));
    }

    limparFiltros(): void {
        this.busca.setValue('', { emitEvent: false });
        this.tipo.setValue(null, { emitEvent: false });
        this.situacao.setValue(null, { emitEvent: false });
        this.ativo.setValue('true', { emitEvent: false });
        this.page = 0;
        this.carregar();
    }

    /** O cartão/botão está no filtro atual (para o aria-pressed e o destaque). */
    selecionado(tipo: number, situacao: number | null): boolean {
        return this.tipo.value === tipo && (this.situacao.value ?? null) === situacao;
    }

    onPage(event: PageEvent): void {
        this.page = event.pageIndex;
        this.pageSize = event.pageSize;
        this.carregar();
    }

    abrir(row: AtividadeListItem, event?: MouseEvent): void {
        abrirRota(this._router, this._route, [row.Id], event);
    }

    /** "há 3 dias" ou "nunca". */
    ultimaAcaoTempo(row: AtividadeListItem): string {
        const texto = textoHa(diasDesde(row.UltimaAcaoEm, this.hoje));
        return texto || 'sem ação';
    }

    ultimaAcaoRotulo(row: AtividadeListItem): string {
        return row.UltimaAcaoTipo ? (this.atividadeRotulo[row.UltimaAcaoTipo] ?? '') : '';
    }

    /** Texto neutro da conta Gratuito (que não tem selo). */
    textoGratuito(row: AtividadeListItem): string {
        return textoCandidatura(row.UltimaAcaoEm, this.hoje);
    }

    // ESC (diretiva): fecha a ficha.
    aoEsc(): void {
        if (this.detailsDrawer?.opened) {
            this.detailsDrawer.close();
        }
    }

    fecharFicha(): void {
        this.detailsDrawer?.close();
    }

    onFichaFechada(): void {
        // Volta à rota da listagem quando o drawer é fechado (backdrop/ESC)
        if (this._route.firstChild) {
            this._router.navigate(['./'], { relativeTo: this._route });
        }
    }

    private montarCartoes(): void {
        const r = this.resumo;
        if (!r) {
            this.cartoes = [];
            return;
        }
        const uso = (tipo: number, titulo: string, t: AtividadeResumo['Coordenadores']): CartaoUso => ({
            tipo, titulo, total: t.Total, usando: t.Com7Dias, esfriando: Math.max(t.Com30Dias - t.Com7Dias, 0), paradas: t.Paradas, com30: t.Com30Dias,
        });
        this.cartoes = [
            uso(TipoContaUso.Coordenador, 'Coordenadores', r.Coordenadores),
            uso(TipoContaUso.FotografoPago, 'Fotógrafos pagos', r.FotografosPagos),
            { tipo: TipoContaUso.Gratuito, titulo: 'Gratuitos', total: r.Gratuitos.Total, candidataram30: r.Gratuitos.Com30Dias },
        ];
    }

    private aplicar(resp: PaginatedResponse<AtividadeListItem>): void {
        this.dataSource.data = resp.Data ?? [];
        this.totalCount = resp.TotalCount ?? 0;
        this.page = Math.max((resp.Page ?? 1) - 1, 0);
        this.pageSize = resp.PageSize ?? this.pageSize;
    }

    private sincronizarFicha(): void {
        if (this._route.firstChild) {
            this.detailsDrawer?.open();
        } else {
            this.detailsDrawer?.close();
        }
    }
}
