import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Title } from '@angular/platform-browser';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { Subscription } from 'rxjs';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { AssinaturaService } from 'app/services/assinatura.service';
import { GenericValidator } from 'app/utils/GenericValidator';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { formatarMoeda } from 'app/utils/moeda';

// Minha assinatura (plano 32): prepara o cadastro de pagamento da conta. Nada é cobrado nesta etapa.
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
    // Começa desabilitado (fora da validação): só vale quando a conta não tem documento.
    readonly form = this._fb.group({
        ASS_CPF_CNPJ: [{ value: '', disabled: true }, [Validators.required, GenericValidator.isValidCpfOrCnpj()]],
    });

    situacao?: SituacaoAssinatura;
    carregando = false;
    enviando = false;
    erroCarga = '';
    erroEnvio = '';
    sucesso = '';

    private _consulta?: Subscription;
    private _envio?: Subscription;

    constructor(
        private _fb: FormBuilder,
        private _service: AssinaturaService,
        private _title: Title,
    ) { }

    ngOnInit(): void {
        this._title.setTitle('Minha assinatura');
        this.carregar();
    }

    ngOnDestroy(): void {
        this._consulta?.unsubscribe();
        this._envio?.unsubscribe();
    }

    carregar(): void {
        this.carregando = true;
        this.erroCarga = '';
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.aplicar(situacao);
                this.carregando = false;
            },
            error: error => {
                this.erroCarga = mensagemErro(error, 'Não foi possível carregar sua assinatura.');
                this.carregando = false;
            },
        });
    }

    continuar(): void {
        // Enter no campo também passa por aqui: não envia duas vezes.
        if (this.enviando || !this.situacao?.Disponivel) {
            return;
        }
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            return;
        }

        const documento = this.situacao.PrecisaDocumento ? this.form.getRawValue().ASS_CPF_CNPJ : null;
        this.enviando = true;
        this.erroEnvio = '';
        this._envio = this._service.PrepararCliente({ ASS_CPF_CNPJ: documento?.replace(/\D/g, '') || null }).subscribe({
            next: resposta => {
                this.sucesso = resposta.Mensagem;
                this.enviando = false;
            },
            error: error => {
                this.erroEnvio = mensagemErro(error, 'Não foi possível preparar o pagamento agora. Tente de novo em alguns minutos.');
                this.reconsultar();
            },
        });
    }

    erroDocumento(): string {
        const e = this.form.controls.ASS_CPF_CNPJ.errors;
        if (!e) { return ''; }
        if (e['required']) { return 'Informe o CPF ou CNPJ para continuar.'; }
        if (e['mask']) { return 'CPF/CNPJ incompleto.'; }
        return 'CPF/CNPJ inválido.';
    }

    // Depois de um erro o documento pode já ter sido gravado: consulta de novo sem esconder a mensagem.
    // O botão continua desativado até a resposta; se a consulta falhar, a tela fica como está.
    private reconsultar(): void {
        this._consulta?.unsubscribe();
        this._consulta = this._service.Situacao().subscribe({
            next: situacao => {
                this.aplicar(situacao);
                this.enviando = false;
            },
            error: () => (this.enviando = false),
        });
    }

    private aplicar(situacao: SituacaoAssinatura): void {
        this.situacao = situacao;
        const campo = this.form.controls.ASS_CPF_CNPJ;
        if (situacao.Disponivel && situacao.PrecisaDocumento) {
            campo.enable();
        } else {
            campo.disable();
        }
    }
}
