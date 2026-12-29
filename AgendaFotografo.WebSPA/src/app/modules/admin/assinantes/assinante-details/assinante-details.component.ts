import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivatedRoute, Router } from '@angular/router';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { Observable, Subject, finalize, takeUntil, tap } from 'rxjs';
import { PlanoOpcao } from 'app/models/DTOs/responses/PlanoOpcao';
import { Assinante } from 'app/models/entities/Assinante';
import { AssinanteService } from 'app/services/assinante.service';
import { ORIGEM_ASSINANTE_ROTULO } from 'app/models/enums/OrigemAssinante';
import { TipoAssinante } from 'app/models/enums/TipoAssinante';
import { formatarDataIso, hojeIso, parseDataIso, somarDiasIso } from 'app/utils/data-evento';
import { SeloAssinatura, seloAssinatura } from 'app/utils/assinatura';
import { testeEmAlerta, textoTeste } from 'app/utils/teste-gratis';
import { assinaturaVigente, selosPagamento } from 'app/utils/assinatura-admin';
import { GenericValidator } from 'app/utils/GenericValidator';
import { emailTolerante } from 'app/utils/email-validator';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { AssinanteAcoesService } from '../assinante-acoes.service';
import { abrirSenhaTemporaria } from '../senha-temporaria-dialog/senha-temporaria-dialog.component';

// Mesma regra da API (TelefonePolicy): DDD + número = 10 ou 11 dígitos; vazio é válido (campo opcional).
function telefoneValido(control: AbstractControl): ValidationErrors | null {
    const digitos = String(control.value ?? '').replace(/\D/g, '');
    return !digitos || digitos.length === 10 || digitos.length === 11 ? null : { telefone: true };
}

@Component({
    standalone: true,
    selector: 'assinante-details',
    templateUrl: './assinante-details.component.html',
    host: { class: 'flex flex-col flex-auto min-h-0 h-full w-full px-4 sm:px-6 md:px-8 pb-6' },
    providers: [provideNgxMask()],
    imports: [
        CommonModule, ReactiveFormsModule, NgxMaskDirective,
        MatButtonModule, MatCheckboxModule, MatDatepickerModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, MatSelectModule,
    ],
})
export class AssinanteDetailsComponent implements OnInit, OnDestroy {
    form: FormGroup;
    // Preenchido na edição (vem do resolver e é atualizado pelas ações Bloquear/Reativar/Redefinir).
    assinante?: Assinante;
    /** Planos 34 e 37: selo da assinatura e selos de bloqueio por pagamento e pendência. */
    selo: SeloAssinatura | null = null;
    selos: SeloAssinatura[] = [];
    readonly testeMin = new Date(2000, 0, 1);
    readonly testeMax = new Date(2100, 11, 31);
    readonly origemRotulo = ORIGEM_ASSINANTE_ROTULO;
    /** Novo (plano 24): planos ativos, sem o Gratuito (plano 26), para o select; a primeira opção é "Padrão do autocadastro" (envia null). */
    planos: PlanoOpcao[] = [];
    readonly textoTeste = textoTeste;
    readonly testeEmAlerta = testeEmAlerta;
    salvando = false;
    acaoEmAndamento = false;
    // Plano 32: o ASS_CPF_CNPJ que a API devolveu (não o valor do campo). Vai no Atualizar para a ficha antiga não apagar nem trocar
    // um documento gravado depois que ela foi aberta.
    private _documentoAoAbrir: string | null = null;
    private _destroy$ = new Subject<void>();

    constructor(
        private _fb: FormBuilder,
        private _route: ActivatedRoute,
        private _router: Router,
        private _service: AssinanteService,
        private _acoes: AssinanteAcoesService,
        private _dialog: MatDialog,
        private _snackBar: MatSnackBar,
    ) { }

    /**
     * Conta Gratuito (ASS_TIPO = 2; o fotógrafo gratuito dos planos 20, 21 e 23): o documento (CPF ou CNPJ) é obrigatório e a
     * conta não tem teste grátis.
     */
    get ehFotografo(): boolean {
        return this.assinante?.ASS_TIPO === TipoAssinante.Fotografo;
    }

    get ehNovo(): boolean {
        return !this.assinante?.Id;
    }

    ngOnInit(): void {
        this.form = this._fb.group({
            ASS_NOME: ['', [Validators.required, Validators.maxLength(200)]],
            ASS_EMAIL: ['', [Validators.required, emailTolerante, Validators.maxLength(200)]],
            // Mesma regra da API: CPF (11 dígitos) ou CNPJ (14) com dígitos verificadores corretos; opcional.
            ASS_CPF_CNPJ: ['', [GenericValidator.isValidCpfOrCnpj()]],
            ASS_TELEFONE: ['', [telefoneValido]],
            // Sem prazo = ASS_TESTE_ATE nulo. Marcada, a data fica desabilitada (e fora da validação).
            SEM_PRAZO: [true],
            ASS_TESTE_ATE: [{ value: null as Date | null, disabled: true }, [Validators.required]],
            // Só no Novo (plano 24): null = plano do autocadastro.
            ASS_PLANO_ID: [null as string | null],
        });
        this.form.get('SEM_PRAZO')!.valueChanges.pipe(takeUntil(this._destroy$)).subscribe(sem => this.aplicarSemPrazo(!!sem));

        // Reage a mudanças de rota (:id -> outro :id, ou :id -> novo) reaproveitando o componente.
        this._route.data.pipe(takeUntil(this._destroy$)).subscribe(data => {
            const assinante = data['data']?.assinante as Assinante | undefined;
            this.planos = data['data']?.planos ?? [];
            if (assinante) {
                this.mostrar(assinante);
                this._documentoAoAbrir = assinante.ASS_CPF_CNPJ ?? null;
                this.aplicarDocumento(assinante);
                this.form.reset({
                    ASS_NOME: assinante.ASS_NOME,
                    ASS_EMAIL: assinante.ASS_EMAIL,
                    ASS_CPF_CNPJ: assinante.ASS_CPF_CNPJ ?? '',
                    ASS_TELEFONE: assinante.ASS_TELEFONE ?? '',
                    SEM_PRAZO: !assinante.ASS_TESTE_ATE,
                    ASS_TESTE_ATE: parseDataIso(assinante.ASS_TESTE_ATE),
                    ASS_PLANO_ID: null,
                });
                this.aplicarTeste(assinante);
            } else {
                this.assinante = undefined;
                this.selo = null;
                this.selos = [];
                this._documentoAoAbrir = null;
                this.form.get('ASS_CPF_CNPJ')!.setValidators([GenericValidator.isValidCpfOrCnpj()]);
                // Criado pelo Admin: o padrão é sem prazo.
                this.form.reset({ ASS_NOME: '', ASS_EMAIL: '', ASS_CPF_CNPJ: '', ASS_TELEFONE: '', SEM_PRAZO: true, ASS_TESTE_ATE: null, ASS_PLANO_ID: null });
                this.aplicarSemPrazo(true);
            }
        });
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
    }

    salvar(): void {
        if (this.salvando || this.acaoEmAndamento) {
            return;
        }
        if (this.form.invalid) {
            this.form.markAllAsTouched();
            this._snackBar.open('Verifique os campos destacados em vermelho antes de salvar.', 'X', { duration: 5000 });
            return;
        }

        const v = this.form.getRawValue();
        const body: Assinante = {
            Id: this.assinante?.Id,
            ASS_NOME: (v.ASS_NOME ?? '').trim(),
            ASS_EMAIL: (v.ASS_EMAIL ?? '').trim(),
            ASS_CPF_CNPJ: v.ASS_CPF_CNPJ || null,
            ASS_TELEFONE: v.ASS_TELEFONE || null,
            // Fotógrafo não tem teste (plano 21): sempre null.
            ASS_TESTE_ATE: this.ehFotografo || v.SEM_PRAZO || !v.ASS_TESTE_ATE ? null : formatarDataIso(v.ASS_TESTE_ATE),
        };

        this.salvando = true;
        if (body.Id) {
            body.DocumentoAoAbrir = this._documentoAoAbrir;
            // Plano 37: tirar a data ("Sem prazo") de conta com assinatura cancela a assinatura antes, num passo só.
            const viraSemPrazo = !this.ehFotografo && !body.ASS_TESTE_ATE && !!this.assinante!.ASS_TESTE_ATE;
            const conta = { ...this.assinante!, Id: body.Id, AssinaturaStatus: viraSemPrazo ? this.assinante!.AssinaturaStatus : null };
            const salvar = (): Observable<Assinante> => this._service.Update(body).pipe(tap(salvo => {
                // Plano 32: a ficha foi salva; o AvisoAsaas só avisa que o Asaas não foi atualizado (não é erro).
                this._snackBar.open(salvo?.AvisoAsaas || 'Assinante salvo com sucesso.', 'X', { duration: salvo?.AvisoAsaas ? 10000 : 4000 });
                this._service.NotificarAlteracao();
                this.voltar();
            }));
            this._acoes.salvarFicha(conta, salvar).pipe(finalize(() => (this.salvando = false))).subscribe(atualizado => {
                this.mostrar(atualizado);
                this.receberDocumento(atualizado);
            });
            return;
        }

        delete body.Id;
        // Plano 24: null = plano do autocadastro (a API confere se existe e está ativo).
        body.ASS_PLANO_ID = v.ASS_PLANO_ID || null;
        this._service.Add(body).subscribe({
            next: resp => {
                this.salvando = false;
                this._service.NotificarAlteracao();
                // A senha temporária aparece uma única vez, neste modal; não é guardada em lugar nenhum.
                abrirSenhaTemporaria(this._dialog, resp.Assinante.ASS_NOME, resp.Assinante.ASS_EMAIL, resp.SenhaTemporaria);
                this._snackBar.open('Assinante criado com sucesso.', 'X', { duration: 4000 });
                this.voltar();
            },
            error: error => this.falhaAoSalvar(error),
        });
    }

    /** Plano 37: a assinatura só pode ser cancelada quando está vigente. */
    get temAssinaturaVigente(): boolean {
        return assinaturaVigente(this.assinante?.AssinaturaStatus);
    }

    /** "Conferir agora": conta com plano, ou a que já teve assinatura. */
    get podeConferir(): boolean {
        return !this.ehFotografo || !!this.assinante?.AssinaturaStatus || !!this.assinante?.AssinaturaPendencia;
    }

    conferirAssinatura(): void {
        this.executar(this._acoes.conferirAssinatura(this.assinante!));
    }

    cancelarAssinatura(): void {
        this.executar(this._acoes.cancelarAssinatura(this.assinante as any));
    }

    /** Plano 37: prazo de 30 dias contados de hoje ou da data atual, o que for maior. Só vale depois de salvar. */
    somarTrintaDias(): void {
        const atual = this.form.get('ASS_TESTE_ATE')!.value as Date | null;
        const hoje = hojeIso();
        const base = atual && formatarDataIso(atual) > hoje ? formatarDataIso(atual) : hoje;
        this.form.get('SEM_PRAZO')!.setValue(false);
        this.form.get('ASS_TESTE_ATE')!.setValue(parseDataIso(somarDiasIso(base, 30)));
        this.form.markAsDirty();
    }

    bloquear(): void {
        this.executar(this._acoes.bloquear(this.assinante as any));
    }

    reativar(): void {
        this.executar(this._acoes.reativar(this.assinante as any));
    }

    redefinirAcesso(): void {
        this.executar(this._acoes.redefinirAcesso(this.assinante as any));
    }

    // Plano 24: troca de plano ou Gratuito. A resposta pode mudar o tipo da conta: ajusta o CPF/CNPJ obrigatório e o teste,
    // sem mexer nos outros campos (edições em andamento continuam).
    alterarPlano(): void {
        if (this.acaoEmAndamento || this.salvando || !this.assinante?.Id) {
            return;
        }
        this.acaoEmAndamento = true;
        this._acoes.alterarPlano(this.assinante as any).subscribe({
            next: atualizado => {
                this.mostrar(atualizado);
                this.receberDocumento(atualizado);
                this.aplicarDocumento(atualizado);
                this.form.get('ASS_CPF_CNPJ')!.updateValueAndValidity({ emitEvent: false });
                if (atualizado.ASS_TIPO === TipoAssinante.Fotografo) {
                    // Gratuito não tem teste (a API zera o ASS_TESTE_ATE).
                    this.form.get('ASS_TESTE_ATE')!.setValue(null, { emitEvent: false });
                }
                this.aplicarTeste(atualizado);
                this.acaoEmAndamento = false;
            },
            error: () => (this.acaoEmAndamento = false),
            complete: () => (this.acaoEmAndamento = false),
        });
    }

    /** Texto do plano na ficha: nome do plano ou Gratuito (plano 26: o PlanoNome vem também no Gratuito, que pode ser renomeado). */
    get textoPlano(): string {
        if (this.ehFotografo) {
            return `${this.assinante?.PlanoNome || 'Gratuito'} (só vê a agenda)`;
        }
        return this.assinante?.PlanoNome || 'Sem plano';
    }

    // Dados novos da API numa ficha aberta. Se o campo não foi editado, ele e o documento de referência acompanham a API; se foi,
    // os dois ficam como estão e a API recusa o salvar caso o documento tenha mudado (atualizar só a referência liberaria a troca).
    private receberDocumento(assinante: Assinante): void {
        const campo = this.form.get('ASS_CPF_CNPJ')!;
        const digitos = (valor: unknown): string => String(valor ?? '').replace(/\D/g, '');
        if (digitos(campo.value) === digitos(this._documentoAoAbrir)) {
            this._documentoAoAbrir = assinante.ASS_CPF_CNPJ ?? null;
            campo.setValue(this._documentoAoAbrir ?? '', { emitEvent: false });
        }
    }

    // Gratuito: CPF ou CNPJ obrigatório; com plano: CPF ou CNPJ, opcional (como antes).
    private aplicarDocumento(assinante: Assinante): void {
        this.form.get('ASS_CPF_CNPJ')!.setValidators(assinante.ASS_TIPO === TipoAssinante.Fotografo
            ? [Validators.required, GenericValidator.isValidCpfOrCnpj()]
            : [GenericValidator.isValidCpfOrCnpj()]);
    }

    // Conta Gratuito não tem teste (plano 21): o controle fica sem prazo e desabilitado (fora da validação).
    private aplicarTeste(assinante: Assinante): void {
        const semPrazo = assinante.ASS_TIPO === TipoAssinante.Fotografo || !assinante.ASS_TESTE_ATE;
        this.form.get('SEM_PRAZO')!.setValue(semPrazo, { emitEvent: false });
        this.aplicarSemPrazo(semPrazo);
    }

    private aplicarSemPrazo(sem: boolean): void {
        const data = this.form.get('ASS_TESTE_ATE')!;
        if (sem) {
            data.disable({ emitEvent: false });
        } else {
            data.enable({ emitEvent: false });
        }
    }

    // Uma mensagem por campo.
    erro(nome: string): string {
        const e = this.form.get(nome)?.errors;
        if (!e) { return ''; }
        if (e['matDatepickerParse']) { return 'Data inválida.'; }
        if (e['matDatepickerMin'] || e['matDatepickerMax']) { return 'Use uma data entre 2000 e 2100.'; }
        if (e['required']) { return nome === 'ASS_TESTE_ATE' ? 'Informe a data ou marque "Sem prazo".' : 'Campo obrigatório.'; }
        if (e['email']) { return 'E-mail inválido.'; }
        if (e['maxlength']) { return `Máximo de ${e['maxlength'].requiredLength} caracteres.`; }
        if (e['telefone']) { return 'Telefone inválido (informe DDD + número).'; }
        if (e['cpfOrCnpjNotValid']) { return 'CPF/CNPJ inválido.'; }
        if (e['mask']) { return nome === 'ASS_TELEFONE' ? 'Telefone incompleto (DDD + número).' : 'CPF/CNPJ incompleto.'; }
        return 'Valor inválido.';
    }

    voltar(): void {
        this._router.navigate(['../'], { relativeTo: this._route });
    }

    private executar(acao: Observable<Assinante>): void {
        if (this.acaoEmAndamento) {
            return;
        }
        this.acaoEmAndamento = true;
        acao.subscribe({
            next: atualizado => {
                this.mostrar(atualizado);
                this.receberDocumento(atualizado);
                this.acaoEmAndamento = false;
            },
            error: () => (this.acaoEmAndamento = false),
            complete: () => (this.acaoEmAndamento = false),
        });
    }

    private mostrar(assinante: Assinante): void {
        this.assinante = assinante;
        this.selo = seloAssinatura(assinante);
        this.selos = selosPagamento(assinante);
    }

    private falhaAoSalvar(error: any): void {
        this.salvando = false;
        this._snackBar.open(mensagemErro(error, 'Não foi possível salvar o assinante.'), 'X', { duration: 6000 });
    }
}
