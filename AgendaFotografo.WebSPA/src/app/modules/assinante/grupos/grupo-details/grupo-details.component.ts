import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router } from '@angular/router';
import { FuseConfirmationService } from '@fuse/services/confirmation';
import { Subject, filter, takeUntil } from 'rxjs';
import { Opcao } from 'app/models/DTOs/responses/Opcao';
import { Grupo } from 'app/models/entities/Grupo';
import { GrupoService } from 'app/services/grupo.service';
import { mensagemErro } from 'app/utils/mensagem-erro';

@Component({
    standalone: true,
    selector: 'grupo-details',
    templateUrl: './grupo-details.component.html',
    host: { class: 'flex flex-col flex-auto min-h-0 h-full w-full px-4 sm:px-6 md:px-8 pb-6' },
    imports: [
        CommonModule, ReactiveFormsModule,
        MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, MatSelectModule,
    ],
})
export class GrupoDetailsComponent implements OnInit, OnDestroy {
    form: FormGroup;
    // Preenchido na edição (vem do resolver e é atualizado por Inativar/Ativar).
    grupo?: Grupo;
    // Membros ativos + os que já estão no grupo (inclusive inativos, que a API deixa manter).
    opcoesMembros: Opcao[] = [];
    salvando = false;
    acaoEmAndamento = false;
    private _destroy$ = new Subject<void>();

    constructor(
        private _fb: FormBuilder,
        private _route: ActivatedRoute,
        private _router: Router,
        private _service: GrupoService,
        private _confirmacao: FuseConfirmationService,
        private _snackBar: MatSnackBar,
    ) { }

    get ehNovo(): boolean {
        return !this.grupo?.Id;
    }

    get selecionados(): Opcao[] {
        const ids: string[] = this.form?.get('MembroIds')?.value ?? [];
        return ids.map(id => this.opcoesMembros.find(o => o.Id === id)).filter((o): o is Opcao => !!o);
    }

    ngOnInit(): void {
        this.form = this._fb.group({
            GRU_NOME: ['', [Validators.required, Validators.maxLength(60)]],
            MembroIds: [[] as string[]],
        });

        // Reage a mudanças de rota (:id -> outro :id, ou :id -> novo) reaproveitando o componente.
        this._route.data.pipe(takeUntil(this._destroy$)).subscribe(data => {
            const d = data['data'];
            this.definirGrupo(d?.grupo as Grupo | undefined, (d?.membros ?? []) as Opcao[]);
        });
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
    }

    tirar(id: string): void {
        const atuais: string[] = this.form.get('MembroIds')!.value ?? [];
        this.form.get('MembroIds')!.setValue(atuais.filter(x => x !== id));
        this.form.get('MembroIds')!.markAsDirty();
    }

    salvar(): void {
        if (this.salvando) {
            return;
        }
        // Espaços não contam: o nome é aparado antes de validar (a API também faz Trim).
        const nome = (this.form.get('GRU_NOME')?.value ?? '').trim();
        this.form.get('GRU_NOME')?.setValue(nome);
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            this._snackBar.open('Verifique os campos destacados em vermelho antes de salvar.', 'X', { duration: 5000 });
            return;
        }

        const body: Grupo = { Id: this.grupo?.Id, GRU_NOME: nome, MembroIds: this.form.get('MembroIds')!.value ?? [] };
        this.salvando = true;

        if (body.Id) {
            this._service.Update(body).subscribe({
                next: () => this.sucessoAoSalvar(),
                error: error => this.falhaAoSalvar(error),
            });
            return;
        }

        delete body.Id;
        this._service.Add(body).subscribe({
            next: () => this.sucessoAoSalvar(),
            error: error => this.falhaAoSalvar(error),
        });
    }

    inativar(): void {
        this.confirmar(
            'Inativar grupo',
            `Inativar "${this.grupo?.GRU_NOME}"? Ele deixa de liberar vagas nos eventos, mas pode ser reativado depois.`,
            'Inativar', 'warn', 'heroicons_outline:no-symbol',
            () => this._service.Inativar(this.grupo!.Id!), 'Grupo inativado.', 'Não foi possível inativar o grupo.',
        );
    }

    ativar(): void {
        this.confirmar(
            'Ativar grupo',
            `Ativar "${this.grupo?.GRU_NOME}"?`,
            'Ativar', 'primary', 'heroicons_outline:check-circle',
            () => this._service.Ativar(this.grupo!.Id!), 'Grupo ativado.', 'Não foi possível ativar o grupo.',
        );
    }

    erro(nome: string): string {
        const e = this.form.get(nome)?.errors;
        if (!e) { return ''; }
        if (e['required']) { return 'Campo obrigatório.'; }
        if (e['maxlength']) { return `Máximo de ${e['maxlength'].requiredLength} caracteres.`; }
        return 'Valor inválido.';
    }

    voltar(): void {
        this._router.navigate(['../'], { relativeTo: this._route });
    }

    private definirGrupo(grupo: Grupo | undefined, ativos: Opcao[]): void {
        this.grupo = grupo;
        const extras: Opcao[] = (grupo?.Membros ?? [])
            .filter(m => !ativos.some(a => a.Id === m.Id))
            .map(m => ({ Id: m.Id, Nome: m.MEM_ATIVO ? m.MEM_NOME : `${m.MEM_NOME} (inativo)` }));
        this.opcoesMembros = [...ativos, ...extras].sort((a, b) => a.Nome.localeCompare(b.Nome, 'pt-BR'));
        this.form.reset({ GRU_NOME: grupo?.GRU_NOME ?? '', MembroIds: grupo?.MembroIds ?? [] });
    }

    private confirmar(
        title: string, message: string, rotuloOk: string, cor: 'primary' | 'warn', icone: string,
        acao: () => ReturnType<GrupoService['Inativar']>, sucesso: string, padrao: string,
    ): void {
        if (this.acaoEmAndamento || !this.grupo?.Id) {
            return;
        }
        this._confirmacao.open({
            title,
            message,
            icon: { show: true, name: icone, color: cor },
            actions: { cancel: { label: 'Cancelar' }, confirm: { label: rotuloOk, color: cor } },
            dismissible: true,
        }).afterClosed().pipe(filter(r => r === 'confirmed')).subscribe(() => {
            this.acaoEmAndamento = true;
            acao().subscribe({
                next: atualizado => {
                    this.grupo = atualizado;
                    this.acaoEmAndamento = false;
                    this._snackBar.open(sucesso, 'X', { duration: 4000 });
                    this._service.NotificarAlteracao();
                },
                error: error => {
                    this.acaoEmAndamento = false;
                    this._snackBar.open(mensagemErro(error, padrao), 'X', { duration: 6000 });
                },
            });
        });
    }

    private sucessoAoSalvar(): void {
        this.salvando = false;
        this._snackBar.open('Grupo salvo com sucesso.', 'X', { duration: 4000 });
        this._service.NotificarAlteracao();
        this.voltar();
    }

    private falhaAoSalvar(error: any): void {
        this.salvando = false;
        this._snackBar.open(mensagemErro(error, 'Não foi possível salvar o grupo.'), 'X', { duration: 6000 });
    }
}
