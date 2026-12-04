import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Opcao } from 'app/models/DTOs/responses/Opcao';
import { Grupo } from 'app/models/entities/Grupo';
import { GrupoService } from 'app/services/grupo.service';
import { MembroService } from 'app/services/membro.service';
import { mensagemErro } from 'app/utils/mensagem-erro';

// Cadastro rápido de grupo (plano 25) dentro da seção Candidaturas: nome + membros (POST api/Grupo/Criar). Fecha devolvendo o grupo criado.
@Component({
    standalone: true,
    selector: 'app-grupo-rapido-dialog',
    template: `
        <h2 mat-dialog-title>Novo grupo</h2>
        <mat-dialog-content class="!pt-2">
            <form id="form-grupo-rapido" [formGroup]="form" (ngSubmit)="salvar()" novalidate class="flex flex-col gap-1">
                <mat-form-field appearance="fill" floatLabel="always" class="fuse-mat-rounded fuse-mat-dense w-full">
                    <mat-label>Nome</mat-label>
                    <input matInput formControlName="GRU_NOME" maxlength="60" autocomplete="off" placeholder="Ex.: CrossFit, Noturna" cdkFocusInitial>
                    <mat-error>{{ form.get('GRU_NOME')?.hasError('required') ? 'Campo obrigatório.' : 'Máximo de 60 caracteres.' }}</mat-error>
                </mat-form-field>
                <mat-form-field appearance="fill" floatLabel="always" class="fuse-mat-rounded fuse-mat-dense w-full">
                    <mat-label>Membros</mat-label>
                    <mat-select formControlName="MembroIds" multiple placeholder="Escolha os membros do grupo">
                        <mat-option *ngFor="let m of membros" [value]="m.Id">{{ m.Nome }}</mat-option>
                    </mat-select>
                </mat-form-field>
            </form>
        </mat-dialog-content>
        <mat-dialog-actions align="end">
            <button mat-button type="button" [disabled]="salvando" (click)="fechar()">Cancelar</button>
            <button mat-flat-button color="primary" type="submit" form="form-grupo-rapido" [disabled]="salvando">
                <mat-progress-spinner *ngIf="salvando" diameter="20" mode="indeterminate"></mat-progress-spinner>
                <span *ngIf="!salvando">Salvar</span>
            </button>
        </mat-dialog-actions>
    `,
    imports: [
        CommonModule, ReactiveFormsModule, MatButtonModule, MatDialogModule, MatFormFieldModule, MatIconModule, MatInputModule,
        MatProgressSpinnerModule, MatSelectModule,
    ],
})
export class GrupoRapidoDialogComponent implements OnInit {
    form: FormGroup;
    membros: Opcao[] = [];
    salvando = false;

    constructor(
        private _fb: FormBuilder,
        private _ref: MatDialogRef<GrupoRapidoDialogComponent, Grupo>,
        private _grupos: GrupoService,
        private _membros: MembroService,
        private _snackBar: MatSnackBar,
    ) {
        this.form = this._fb.group({
            GRU_NOME: ['', [Validators.required, Validators.maxLength(60)]],
            MembroIds: [[] as string[]],
        });
    }

    ngOnInit(): void {
        this._membros.Opcoes(true).subscribe({
            next: m => (this.membros = m),
            error: error => this._snackBar.open(mensagemErro(error, 'Não foi possível carregar os membros.'), 'X', { duration: 6000 }),
        });
    }

    fechar(): void {
        this._ref.close();
    }

    salvar(): void {
        if (this.salvando) {
            return;
        }
        const nome = (this.form.get('GRU_NOME')!.value ?? '').trim();
        this.form.get('GRU_NOME')!.setValue(nome);
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            return;
        }
        this.salvando = true;
        this._grupos.Add({ GRU_NOME: nome, MembroIds: this.form.get('MembroIds')!.value ?? [] }).subscribe({
            next: grupo => {
                this.salvando = false;
                this._grupos.NotificarAlteracao();
                this._ref.close(grupo);
            },
            error: error => {
                this.salvando = false;
                this._snackBar.open(mensagemErro(error, 'Não foi possível criar o grupo.'), 'X', { duration: 6000 });
            },
        });
    }
}
