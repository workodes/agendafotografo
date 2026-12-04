import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnDestroy, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router } from '@angular/router';
import { FuseConfirmationService } from '@fuse/services/confirmation';
import { Subject, filter, takeUntil } from 'rxjs';
import { AuthService } from 'app/core/auth/auth.service';
import { VagaEventoModel } from 'app/models/DTOs/responses/VagaItem';
import { StatusCandidatura, STATUS_CANDIDATURA_COR, STATUS_CANDIDATURA_ROTULO_CANDIDATO } from 'app/models/enums/StatusCandidatura';
import { VagaService } from 'app/services/vaga.service';
import { diaSemana, formatarData, formatarHora } from 'app/utils/data-evento';
import { localCidade } from 'app/utils/local-evento';
import { mensagemErro } from 'app/utils/mensagem-erro';

type Estado = 'carregando' | 'vaga' | 'naoEncontrado' | 'erro';

/**
 * Detalhe de uma vaga (plano 25): visual do `escala-detalhe`, com a lista branca da API (nome, data, hora, cidade, local, tipo,
 * coordenador, Informações e flyer). Só interpolação (nunca innerHTML). O flyer vem por blob autenticado, revogado ao trocar de vaga e ao sair.
 */
@Component({
    standalone: true,
    selector: 'vaga-detalhe',
    templateUrl: './vaga-detalhe.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    imports: [CommonModule, MatButtonModule, MatIconModule, MatProgressSpinnerModule],
})
export class VagaDetalheComponent implements OnInit, OnDestroy {
    estado: Estado = 'carregando';
    vaga: VagaEventoModel | null = null;
    mensagemErroPagina = '';
    flyerUrl: string | null = null;
    flyerFalhou = false;
    ocupado = false;

    readonly aguardando = StatusCandidatura.Aguardando;
    readonly rotulo = STATUS_CANDIDATURA_ROTULO_CANDIDATO;
    readonly cor = STATUS_CANDIDATURA_COR;

    private _id = '';
    private _destroy$ = new Subject<void>();

    constructor(
        private _route: ActivatedRoute,
        private _router: Router,
        private _service: VagaService,
        private _auth: AuthService,
        private _confirmacao: FuseConfirmationService,
        private _snackBar: MatSnackBar,
        private _title: Title,
        private _cdr: ChangeDetectorRef,
    ) { }

    private get _prefixo(): string {
        return '/' + (this._auth.getUserRole() ?? '').toLowerCase();
    }

    ngOnInit(): void {
        this._title.setTitle('Vaga');
        this._route.paramMap.pipe(takeUntil(this._destroy$)).subscribe(p => {
            this._id = p.get('id') ?? '';
            this.carregar();
        });
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
        this.revogarFlyer();
    }

    voltar(): void {
        this._router.navigate([this._prefixo, 'vagas']);
    }

    verEscala(): void {
        this._router.navigate([this._prefixo, 'escalas', this._id]);
    }

    get tituloData(): string {
        const e = this.vaga;
        const s = diaSemana(e?.EVE_DATA);
        const dia = s ? `${s.charAt(0).toUpperCase()}${s.slice(1)}, ${formatarData(e?.EVE_DATA)}` : formatarData(e?.EVE_DATA);
        return `${dia} · ${e?.EVE_HORA ? formatarHora(e.EVE_HORA) : 'Hora a confirmar'}`;
    }

    get localCidade(): string {
        return localCidade(this.vaga);
    }

    get prazo(): string {
        return this.vaga?.EVE_CANDIDATURA_PRAZO ? formatarData(this.vaga.EVE_CANDIDATURA_PRAZO) : '';
    }

    carregar(): void {
        this.estado = 'carregando';
        this.revogarFlyer();
        this._service.Get(this._id).pipe(takeUntil(this._destroy$)).subscribe({
            next: vaga => {
                this.vaga = vaga;
                this.estado = 'vaga';
                this._title.setTitle(vaga.EVE_NOME);
                if (vaga.TemFlyer && !this.flyerUrl) {
                    this.baixarFlyer();
                }
                this._cdr.markForCheck();
            },
            error: error => {
                this.vaga = null;
                if (error?.status === 404) {
                    this.estado = 'naoEncontrado';
                } else {
                    this.mensagemErroPagina = mensagemErro(error, 'Não foi possível carregar a vaga. Verifique sua conexão.');
                    this.estado = 'erro';
                }
                this._cdr.markForCheck();
            },
        });
    }

    candidatar(): void {
        if (this.ocupado) {
            return;
        }
        this.ocupado = true;
        this._service.Candidatar(this._id).subscribe({
            next: resp => {
                this.ocupado = false;
                this._snackBar.open(resp?.Message || 'Candidatura enviada com sucesso', 'X', { duration: 4000 });
                this.recarregar();
            },
            error: error => {
                this.ocupado = false;
                this._snackBar.open(mensagemErro(error, 'Não foi possível enviar a candidatura.'), 'X', { duration: 6000 });
                this.recarregar();
            },
        });
    }

    desistir(): void {
        if (this.ocupado) {
            return;
        }
        this._confirmacao.open({
            title: 'Desistir da candidatura',
            message: `Cancelar a sua candidatura para "${this.vaga?.EVE_NOME}"?`,
            icon: { show: true, name: 'heroicons_outline:hand-raised', color: 'warn' },
            actions: { cancel: { label: 'Voltar' }, confirm: { label: 'Desistir', color: 'warn' } },
            dismissible: true,
        }).afterClosed().pipe(filter(r => r === 'confirmed')).subscribe(() => {
            this.ocupado = true;
            this._service.Desistir(this._id).subscribe({
                next: resp => {
                    this.ocupado = false;
                    this._snackBar.open(resp?.Message || 'Candidatura cancelada com sucesso', 'X', { duration: 4000 });
                    this.recarregar();
                },
                error: error => {
                    this.ocupado = false;
                    this._snackBar.open(mensagemErro(error, 'Não foi possível cancelar a candidatura.'), 'X', { duration: 6000 });
                    this.recarregar();
                },
            });
        });
    }

    // Relê o detalhe sem trocar a tela por spinner nem baixar o flyer de novo.
    private recarregar(): void {
        this._service.Get(this._id).pipe(takeUntil(this._destroy$)).subscribe({
            next: vaga => { this.vaga = vaga; this._cdr.markForCheck(); },
            error: error => {
                if (error?.status === 404) {
                    this.vaga = null;
                    this.estado = 'naoEncontrado';
                    this._cdr.markForCheck();
                }
            },
        });
    }

    private baixarFlyer(): void {
        const id = this._id;
        this._service.Flyer(id).pipe(takeUntil(this._destroy$)).subscribe({
            next: blob => {
                if (this.estado !== 'vaga' || id !== this._id) {
                    return;
                }
                this.revogarFlyer();
                this.flyerUrl = URL.createObjectURL(blob);
                this._cdr.markForCheck();
            },
            error: () => {
                this.flyerFalhou = true;
                this._cdr.markForCheck();
            },
        });
    }

    private revogarFlyer(): void {
        if (this.flyerUrl) {
            URL.revokeObjectURL(this.flyerUrl);
        }
        this.flyerUrl = null;
        this.flyerFalhou = false;
    }
}
