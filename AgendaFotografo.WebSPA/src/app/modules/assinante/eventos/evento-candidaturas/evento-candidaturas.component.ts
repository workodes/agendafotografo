import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatRadioModule } from '@angular/material/radio';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { RouterModule } from '@angular/router';
import { forkJoin } from 'rxjs';
import { EventoCandidaturaModel } from 'app/models/DTOs/requests/EventoCandidaturaModel';
import { EventoCandidatoItem } from 'app/models/DTOs/responses/EventoCandidatoItem';
import { EventoCandidaturaItem } from 'app/models/DTOs/responses/EventoCandidaturaItem';
import { Opcao } from 'app/models/DTOs/responses/Opcao';
import { FUNCAO_MEMBRO_ROTULO } from 'app/models/enums/FuncaoMembro';
import { StatusCandidatura, STATUS_CANDIDATURA_COR, STATUS_CANDIDATURA_ROTULO } from 'app/models/enums/StatusCandidatura';
import { GrupoRapidoDialogComponent } from './grupo-rapido-dialog.component';
import { EventoService } from 'app/services/evento.service';
import { GrupoService } from 'app/services/grupo.service';
import { formatarDataIso, hojeIso, parseDataIso } from 'app/utils/data-evento';
import { textoOutrosEventos } from 'app/utils/escala';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { ModuloPlano } from 'app/models/enums/ModuloPlano';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { DestinoDia, destinoDoDia } from 'app/utils/destino-dia';

// Seção "Candidaturas" da ficha do evento (plano 25, fora do <form>). Em `novo` fica desabilitada. Abertura (toggle, quem pode, prazo,
// vagas) e lista de candidatos com Aprovar e escalar / Recusar. Aprovar escala a pessoa na API: avisa a ficha (`equipeAlterada`)
// para recarregar a Equipe; a ficha chama `recarregarCandidatos()` quando a escala muda por outro caminho.
@Component({
    standalone: true,
    selector: 'app-evento-candidaturas',
    templateUrl: './evento-candidaturas.component.html',
    imports: [
        CommonModule, RouterModule, ReactiveFormsModule,
        MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule,
        MatRadioModule, MatSelectModule, MatSlideToggleModule,
    ],
})
export class EventoCandidaturasComponent implements OnChanges {
    @Input() eventoId?: string | null;
    /** Data do evento ("yyyy-MM-dd"): evento passado não abre candidaturas. */
    @Input() data?: string | null;
    @Input() cancelado = false;

    /** Avisa a ficha (selo "N aguardando") a cada carga ou alteração. */
    @Output() candidaturaChange = new EventEmitter<EventoCandidaturaItem | null>();
    /** A escala mudou (candidato aprovado): a ficha recarrega a Equipe. */
    @Output() equipeAlterada = new EventEmitter<void>();

    form: FormGroup;
    resumo: EventoCandidaturaItem | null = null;
    candidatos: EventoCandidatoItem[] = [];
    grupos: Opcao[] = [];
    carregando = false;
    erroCarga = false;
    salvando = false;
    // Ids de candidaturas com Aprovar/Recusar em andamento.
    private _agindo = new Set<string>();
    private _carregadoDe?: string;

    readonly aguardando = StatusCandidatura.Aguardando;
    readonly aprovada = StatusCandidatura.Aprovada;
    readonly recusada = StatusCandidatura.Recusada;
    readonly statusRotulo = STATUS_CANDIDATURA_ROTULO;
    readonly statusCor = STATUS_CANDIDATURA_COR;
    readonly funcaoRotulo = FUNCAO_MEMBRO_ROTULO;
    readonly textoOutrosEventos = textoOutrosEventos;

    constructor(
        private _fb: FormBuilder,
        private _service: EventoService,
        private _grupoService: GrupoService,
        private _planoModulo: PlanoModuloService,
        private _snackBar: MatSnackBar,
        private _dialog: MatDialog,
    ) {
        this.form = this._fb.group({
            aberta: [false],
            soGrupos: [false],
            grupoIds: [[] as string[]],
            prazo: [null as Date | null],
            vagas: [null as number | null, [Validators.min(1), Validators.max(99)]],
        });
    }

    get soGrupos(): boolean { return !!this.form.get('soGrupos')!.value; }
    get aberta(): boolean { return !!this.form.get('aberta')!.value; }

    /** Evento de hoje ou com data passada (regra 15: a vaga some no dia do evento): a API não deixa abrir. Fechar continua valendo. */
    get passado(): boolean {
        return !!this.data && this.data.substring(0, 10) <= hojeIso();
    }

    /** Limites do datepicker do prazo: de hoje até a véspera do evento (a API barra o resto). */
    get prazoMin(): Date | null { return parseDataIso(hojeIso()); }
    get prazoMax(): Date | null {
        const d = parseDataIso(this.data);
        if (!d) return null;
        d.setDate(d.getDate() - 1);
        return d;
    }

    get bloqueiaAbrir(): boolean {
        return this.cancelado || this.passado;
    }

    /** "Ver o dia" dos alertas de conflito. */
    get destinoDia(): DestinoDia {
        return destinoDoDia(this.data, this._planoModulo.Liberado(ModuloPlano.VisaoSemana));
    }

    ngOnChanges(changes: SimpleChanges): void {
        if (changes['eventoId'] && this.eventoId !== this._carregadoDe) {
            this._carregadoDe = this.eventoId ?? undefined;
            this.resumo = null;
            this.candidatos = [];
            if (this.eventoId) {
                this.carregar();
            }
        }
    }

    carregar(): void {
        if (!this.eventoId) {
            return;
        }
        this.carregando = true;
        this.erroCarga = false;
        forkJoin({
            resumo: this._service.Candidatura(this.eventoId),
            candidatos: this._service.Candidatos(this.eventoId),
            ativos: this._grupoService.Opcoes(true),
            todos: this._grupoService.Opcoes(false),
        }).subscribe({
            next: r => {
                this.carregando = false;
                this.grupos = r.todos.map(g => r.ativos.some(a => a.Id === g.Id) ? g : { Id: g.Id, Nome: `${g.Nome} (inativo)` });
                this.candidatos = r.candidatos;
                this.aplicarResumo(r.resumo);
            },
            error: () => { this.carregando = false; this.erroCarga = true; },
        });
    }

    /** "+ Novo grupo": cria no dialog, recarrega as opções e já marca o grupo criado no select. */
    novoGrupo(): void {
        this._dialog.open(GrupoRapidoDialogComponent, { width: '440px', maxWidth: '95vw', autoFocus: 'first-tabbable' })
            .afterClosed().subscribe(grupo => {
                if (!grupo?.Id) {
                    return;
                }
                forkJoin({ ativos: this._grupoService.Opcoes(true), todos: this._grupoService.Opcoes(false) }).subscribe({
                    next: r => {
                        this.grupos = r.todos.map(g => r.ativos.some(a => a.Id === g.Id) ? g : { Id: g.Id, Nome: `${g.Nome} (inativo)` });
                        const ctrl = this.form.get('grupoIds')!;
                        ctrl.setValue([...(ctrl.value ?? []), grupo.Id]);
                        ctrl.markAsDirty();
                        this.form.markAsDirty();
                    },
                    error: () => this._snackBar.open('Grupo criado, mas não foi possível atualizar a lista. Recarregue a ficha.', 'X', { duration: 6000 }),
                });
            });
    }

    /** Relê resumo e candidatos (a escala mudou por outro caminho: o status da candidatura pode ter mudado). */
    recarregarCandidatos(): void {
        if (!this.eventoId || this.carregando) {
            return;
        }
        forkJoin({
            resumo: this._service.Candidatura(this.eventoId),
            candidatos: this._service.Candidatos(this.eventoId),
        }).subscribe({
            next: r => {
                this.candidatos = r.candidatos;
                this.resumoAtual(r.resumo);
            },
            error: () => { /* mantém a lista na tela */ },
        });
    }

    salvar(): void {
        if (!this.eventoId || this.salvando) {
            return;
        }
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            this._snackBar.open('Vagas deve ficar entre 1 e 99.', 'X', { duration: 5000 });
            return;
        }
        const v = this.form.getRawValue();
        const vagas = v.vagas === null || v.vagas === '' ? null : Number(v.vagas);
        const body: EventoCandidaturaModel = {
            EVE_CANDIDATURA_ABERTA: !!v.aberta,
            EVE_CANDIDATURA_SO_GRUPOS: !!v.soGrupos,
            EVE_CANDIDATURA_PRAZO: v.prazo ? formatarDataIso(v.prazo as Date) : null,
            EVE_CANDIDATURA_VAGAS: vagas,
            GrupoIds: v.soGrupos ? (v.grupoIds ?? []) : [],
        };
        this.salvando = true;
        this._service.AtualizarCandidatura(this.eventoId, body).subscribe({
            next: item => {
                this.salvando = false;
                this.aplicarResumo(item);
                this._snackBar.open(item.EVE_CANDIDATURA_ABERTA ? 'Candidaturas abertas.' : 'Candidaturas fechadas.', 'X', { duration: 3000 });
            },
            error: error => {
                this.salvando = false;
                this._snackBar.open(mensagemErro(error, 'Não foi possível salvar as candidaturas.'), 'X', { duration: 6000 });
            },
        });
    }

    agindo(c: EventoCandidatoItem): boolean {
        return this._agindo.has(c.Id);
    }

    aprovar(c: EventoCandidatoItem): void {
        if (this.agindo(c)) {
            return;
        }
        this._agindo.add(c.Id);
        this._service.AprovarCandidato(c.Id).subscribe({
            next: item => {
                this._agindo.delete(c.Id);
                const conflito = item.OutrosEventos?.length;
                this._snackBar.open(conflito
                    ? `${c.MEM_NOME} aprovado e escalado. Atenção: já está em outro evento no mesmo dia e horário.`
                    : `${c.MEM_NOME} aprovado e escalado.`, 'X', { duration: conflito ? 8000 : 3000 });
                this.equipeAlterada.emit();
                this.recarregarCandidatos();
            },
            error: error => {
                this._agindo.delete(c.Id);
                this._snackBar.open(mensagemErro(error, 'Não foi possível aprovar a candidatura.'), 'X', { duration: 6000 });
                this.recarregarCandidatos();
            },
        });
    }

    recusar(c: EventoCandidatoItem): void {
        if (this.agindo(c)) {
            return;
        }
        this._agindo.add(c.Id);
        this._service.RecusarCandidato(c.Id).subscribe({
            next: () => {
                this._agindo.delete(c.Id);
                this._snackBar.open(`Candidatura de ${c.MEM_NOME} recusada.`, 'X', { duration: 3000 });
                this.recarregarCandidatos();
            },
            error: error => {
                this._agindo.delete(c.Id);
                this._snackBar.open(mensagemErro(error, 'Não foi possível recusar a candidatura.'), 'X', { duration: 6000 });
                this.recarregarCandidatos();
            },
        });
    }

    trackCandidato(_: number, c: EventoCandidatoItem): string {
        return c.Id;
    }

    // Carga/salvamento: o formulário passa a refletir o que a API gravou.
    private aplicarResumo(item: EventoCandidaturaItem): void {
        this.form.reset({
            aberta: item.EVE_CANDIDATURA_ABERTA,
            soGrupos: item.EVE_CANDIDATURA_SO_GRUPOS,
            grupoIds: item.GrupoIds ?? [],
            prazo: parseDataIso(item.EVE_CANDIDATURA_PRAZO),
            vagas: item.EVE_CANDIDATURA_VAGAS ?? null,
        });
        this.resumoAtual(item);
    }

    // Só os contadores (não mexe no que a pessoa está editando).
    private resumoAtual(item: EventoCandidaturaItem): void {
        this.resumo = item;
        this.candidaturaChange.emit(item);
    }
}
