import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, of } from 'rxjs';
import { PlanoOpcao } from 'app/models/DTOs/responses/PlanoOpcao';
import { Assinante } from 'app/models/entities/Assinante';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { TipoAssinante } from 'app/models/enums/TipoAssinante';
import { AssinanteService } from 'app/services/assinante.service';
import { PlanoService } from 'app/services/plano.service';
import { DadosCancelamentoAdmin, MSG_ASSINATURA_ATIVA, assinaturaVigente, textoCancelamentoAdmin } from 'app/utils/assinatura-admin';
import { mensagemErro } from 'app/utils/mensagem-erro';

/** O que o diálogo precisa do assinante (serve para a linha da lista e para a ficha). */
export interface AlterarPlanoDialogData {
    Id: string;
    ASS_NOME: string;
    ASS_TIPO?: number;
    ASS_PLANO_ID?: string | null;
    PlanoNome?: string | null;
    ASS_CPF_CNPJ?: string | null;
    /** Plano 37: assinatura da conta, para o aviso de cancelamento. */
    ASS_TESTE_ATE?: string | null;
    AssinaturaStatus?: StatusAssinatura | null;
    AssinaturaPagoAte?: string | null;
}

/**
 * O assinante atualizado; o erro de quando a assinatura já foi cancelada e a troca de plano falhou; ou o erro do próprio cancelamento
 * (que pode ter cancelado mesmo assim: quem abriu relê a conta).
 */
export type AlterarPlanoDialogResultado = Assinante | { FaltouAlterar: string } | { FalhouCancelar: string };

// "Alterar plano" do assinante (Admin, planos 24 e 26): um select com os planos (Plano/Opcoes só com os ativos, mais o plano
// atual mesmo inativo); o Gratuito é um plano da lista (Gratuito = true) e vem indicado. Os avisos dependem de o plano escolhido
// ser o Gratuito ou não, comparado com o ASS_TIPO de hoje; o próprio diálogo é a confirmação.
// Plano 37: com assinatura vigente, o botão vira "Cancelar a assinatura e continuar" (cancela e troca, em sequência).
// Fecha devolvendo o assinante atualizado (AssinanteModel) quando salvou.
@Component({
    standalone: true,
    selector: 'app-alterar-plano-dialog',
    templateUrl: './alterar-plano-dialog.component.html',
    imports: [
        CommonModule, ReactiveFormsModule,
        MatButtonModule, MatDialogModule, MatFormFieldModule, MatIconModule, MatProgressSpinnerModule, MatSelectModule,
    ],
})
export class AlterarPlanoDialogComponent implements OnInit {
    private _ref = inject(MatDialogRef<AlterarPlanoDialogComponent, AlterarPlanoDialogResultado>);
    private _service = inject(AssinanteService);
    private _planoService = inject(PlanoService);
    private _snackBar = inject(MatSnackBar);
    readonly data = inject<AlterarPlanoDialogData>(MAT_DIALOG_DATA);

    /** Hoje a conta é Gratuito (ASS_TIPO = 2; plano 26: ASS_PLANO_ID = Id do plano Gratuito). */
    readonly eraGratuito = this.data.ASS_TIPO === TipoAssinante.Fotografo;
    plano = new FormControl<string | null>(this.data.ASS_PLANO_ID ?? null);

    planos: PlanoOpcao[] = [];
    carregando = false;
    erroCarga = '';
    salvando = false;
    // Erro da API (400 em texto) mostrado no próprio diálogo.
    erroApi = '';
    /** Vem dos dados da tela ou da recusa da API, quando a tela estava desatualizada. */
    temAssinatura = assinaturaVigente(this.data.AssinaturaStatus);
    private _datas: DadosCancelamentoAdmin = this.data;

    ngOnInit(): void {
        this.plano.valueChanges.subscribe(() => (this.erroApi = ''));
        this.carregar();
    }

    carregar(): void {
        this.carregando = true;
        this.erroCarga = '';
        this._planoService.Opcoes(true, this.data.ASS_PLANO_ID).subscribe({
            next: lista => {
                this.planos = lista ?? [];
                this.carregando = false;
            },
            error: error => {
                this.carregando = false;
                this.erroCarga = mensagemErro(error, 'Não foi possível carregar os planos.');
            },
        });
    }

    /**
     * O plano escolhido é o Gratuito. Pela opção da API; se o plano atual não estiver na lista (ou a conta Gratuito ainda não
     * tiver plano), vale o tipo de hoje.
     */
    get escolhidoGratuito(): boolean {
        const id = this.plano.value;
        const opcao = this.planos.find(p => p.Id === id);
        if (opcao) {
            return opcao.Gratuito;
        }
        return id === (this.data.ASS_PLANO_ID ?? null) ? this.eraGratuito : false;
    }

    /** Troca entre Gratuito e plano (muda a role: a pessoa sai do sistema). */
    get trocaDeTipo(): boolean {
        return !!this.plano.value && this.escolhidoGratuito !== this.eraGratuito;
    }

    /** Conta com plano passando para Gratuito. */
    get paraGratuito(): boolean {
        return !this.eraGratuito && !!this.plano.value && this.escolhidoGratuito;
    }

    /** Continua com plano, só trocou qual. */
    get soTrocaDePlano(): boolean {
        return !this.eraGratuito && !this.escolhidoGratuito && !!this.plano.value && this.plano.value !== (this.data.ASS_PLANO_ID ?? null);
    }

    /** O Gratuito exige o CPF/CNPJ gravado (a API confere de novo). */
    get faltaDocumento(): boolean {
        return this.paraGratuito && !(this.data.ASS_CPF_CNPJ ?? '').trim();
    }

    get mudou(): boolean {
        return this.trocaDeTipo || this.soTrocaDePlano;
    }

    get precisaCancelar(): boolean {
        return this.temAssinatura && this.mudou;
    }

    get textoCancelamento(): string {
        return textoCancelamentoAdmin(this._datas, this.paraGratuito ? 'gratuito' : 'plano');
    }

    get podeSalvar(): boolean {
        if (this.salvando || this.carregando || !!this.erroCarga || !this.mudou || this.faltaDocumento) {
            return false;
        }
        return !!this.plano.value;
    }

    /** Situação atual, em texto (o plano Gratuito pode ter sido renomeado pelo Admin). */
    get situacaoAtual(): string {
        return this.eraGratuito ? `${this.data.PlanoNome || 'Gratuito'} (só vê a agenda)` : (this.data.PlanoNome || 'Sem plano');
    }

    salvar(): void {
        if (!this.podeSalvar) {
            return;
        }
        this.erroApi = '';
        this.salvando = true;
        // O plano confirmado é o do clique, mesmo que o campo mude durante o cancelamento.
        const planoId = this.plano.value!;
        this.plano.disable({ emitEvent: false });
        this._ref.disableClose = true;
        if (!this.precisaCancelar) {
            this.alterar(planoId, false);
            return;
        }
        this._service.CancelarAssinatura(this.data.Id).subscribe({
            next: () => this.alterar(planoId, true),
            error: error => this._ref.close({
                FalhouCancelar: mensagemErro(error, 'Não foi possível confirmar o cancelamento. Confira a assinatura antes de repetir.'),
            }),
        });
    }

    private alterar(planoId: string, cancelou: boolean): void {
        this._service.AlterarPlano({
            Id: this.data.Id,
            ASS_PLANO_ID: planoId,
        }).subscribe({
            next: atualizado => {
                this.salvando = false;
                this._service.NotificarAlteracao();
                this._snackBar.open('Plano alterado.', 'X', { duration: 4000 });
                this._ref.close(atualizado);
            },
            error: error => {
                if (cancelou) {
                    this._ref.close({ FaltouAlterar: mensagemErro(error, 'Não foi possível alterar o plano.') });
                    return;
                }
                if (error?.error === MSG_ASSINATURA_ATIVA) {
                    this.oferecerCancelamento();
                    return;
                }
                this.falhar(error, 'Não foi possível alterar o plano.');
            },
        });
    }

    // A tela estava desatualizada: relê a conta (datas do aviso) e mostra o mesmo passo de cancelar e continuar.
    private oferecerCancelamento(): void {
        this._service.Get(this.data.Id).pipe(catchError(() => of(null))).subscribe(conta => {
            this._datas = conta ?? this.data;
            this.temAssinatura = true;
            this.salvando = false;
            this.plano.enable({ emitEvent: false });
            this._ref.disableClose = false;
        });
    }

    private falhar(error: unknown, padrao: string): void {
        this.salvando = false;
        this.plano.enable({ emitEvent: false });
        this._ref.disableClose = false;
        this.erroApi = mensagemErro(error, padrao);
    }

    cancelar(): void {
        this._ref.close();
    }
}

// 600 px (95vw no celular), do mesmo tamanho dos modais do Financeiro.
export const ALTERAR_PLANO_DIALOG_CONFIG = { width: '600px', maxWidth: '95vw', autoFocus: 'first-tabbable' } as const;
