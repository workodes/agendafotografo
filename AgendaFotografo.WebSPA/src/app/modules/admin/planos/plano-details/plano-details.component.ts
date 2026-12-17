import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, FormControl, FormGroup, FormRecord, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router } from '@angular/router';
import { NgxMaskDirective, provideNgxMask } from 'ngx-mask';
import { Observable, Subject, takeUntil } from 'rxjs';
import { ModuloCatalogoItem, ModulosCatalogo } from 'app/models/DTOs/responses/ModulosCatalogo';
import { Plano } from 'app/models/entities/Plano';
import { RECORRENCIA_PLANO, RecorrenciaPlano } from 'app/models/enums/RecorrenciaPlano';
import { TIPO_PLANO, TipoPlano } from 'app/models/enums/TipoPlano';
import { PlanoService } from 'app/services/plano.service';
import { mensagemErro } from 'app/utils/mensagem-erro';
import { lerValor } from 'app/utils/moeda';
import { VALOR_MAXIMO } from 'app/utils/valor-validator';
import { ModulosPlanoComponent } from '../modulos-plano/modulos-plano.component';
import { PlanoAcoesService } from '../plano-acoes.service';

// Valor do plano: obrigatório, de 0 a 99.999.999,99 (só exibição; o zero vale). O campo usa máscara e pode guardar texto ou número.
function valorPlanoValido(c: AbstractControl): ValidationErrors | null {
    const bruto = c.value;
    if (bruto === null || bruto === undefined || bruto === '') {
        return { required: true };
    }
    const n = lerValor(bruto);
    if (n === null || n < 0) {
        return { valorInvalido: true };
    }
    return n > VALOR_MAXIMO ? { valorMaximo: true } : null;
}

// Ficha do plano (Admin, plano 24), aberta no MatDrawer da lista: nome, valor, recorrência, os módulos liberados (cartões) e a
// seção recolhida "Vitrine na landing". Inativar/Ativar e Excluir à esquerda do rodapé.
// Plano 26: no Gratuito, valor travado em 0 e sem Inativar/Excluir; no plano do autocadastro, "Mostrar na landing" fica marcado e
// travado (a API recusa desligar).
// Plano 27: select "Tipo" (Individual/Organizador, obrigatório, sem valor padrão no Novo; travado em Individual no Gratuito) e, no
// Gratuito, os módulos voltam em modo "vitrine" (marcado = aparece no menu da conta Gratuito com cadeado, sem liberar o uso).
@Component({
    standalone: true,
    selector: 'plano-details',
    templateUrl: './plano-details.component.html',
    host: { class: 'flex flex-col flex-auto min-h-0 h-full w-full px-4 sm:px-6 md:px-8 pb-6' },
    providers: [provideNgxMask()],
    imports: [
        CommonModule, ReactiveFormsModule, NgxMaskDirective,
        MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatProgressSpinnerModule, MatSelectModule, MatSlideToggleModule,
        ModulosPlanoComponent,
    ],
})
export class PlanoDetailsComponent implements OnInit, OnDestroy {
    form: FormGroup;
    /** Texto de cada módulo na vitrine (um controle por módulo do catálogo; só os liberados são enviados). */
    textos = new FormRecord<FormControl<string | null>>({});
    // Preenchido na edição (vem do resolver e é atualizado por Inativar/Ativar).
    plano?: Plano;
    catalogo: ModuloCatalogoItem[] = [];
    sempreLiberados: string[] = [];
    /** Plano 30: o que todo plano Individual tem (a lista "Sempre liberados" usa esta no Individual). */
    sempreLiberadosIndividual: string[] = [];
    /** Módulos liberados (estado da tela; vai no body como Modulos). */
    modulos: number[] = [];
    vitrineAberta = false;
    readonly recorrencias = RECORRENCIA_PLANO;
    readonly tipos = TIPO_PLANO;
    salvando = false;
    acaoEmAndamento = false;
    private _destroy$ = new Subject<void>();

    constructor(
        private _fb: FormBuilder,
        private _route: ActivatedRoute,
        private _router: Router,
        private _service: PlanoService,
        private _acoes: PlanoAcoesService,
        private _snackBar: MatSnackBar,
        private _title: Title,
    ) { }

    get ehNovo(): boolean {
        return !this.plano?.Id;
    }

    /** Plano 26: o plano Gratuito (não é excluído nem inativado, valor sempre 0, módulos não se aplicam). */
    get ehGratuito(): boolean {
        return !!this.plano?.PlanoGratuito;
    }

    /** Plano 30: tipo escolhido agora no formulário (o Gratuito é sempre Individual). */
    get tipoAtual(): number | null {
        return this.ehGratuito ? TipoPlano.Individual : (Number(this.form?.getRawValue().PLA_TIPO) || null);
    }

    get tipoIndividual(): boolean {
        return this.tipoAtual === TipoPlano.Individual;
    }

    /** Plano 30: "Sempre liberados" do tipo escolhido. */
    get sempreLiberadosDoTipo(): string[] {
        return this.tipoIndividual ? this.sempreLiberadosIndividual : this.sempreLiberados;
    }

    /** Plano 30: o plano do autocadastro tem o tipo travado em Organizador. */
    get tipoTravadoOrganizador(): boolean {
        return !!this.plano?.PadraoAutocadastro;
    }

    /** Plano 30: aviso fixo ao trocar o tipo de um plano que já tem assinantes (as contas mudam na hora). */
    get avisoTrocaTipo(): boolean {
        const original = this.plano?.PLA_TIPO;
        return !this.ehNovo && (this.plano?.QtdAssinantes ?? 0) > 0 && !!original && !!this.tipoAtual && this.tipoAtual !== original;
    }

    get podeExcluir(): boolean {
        return !this.ehNovo && !this.plano?.PadraoAutocadastro && !this.ehGratuito && (this.plano?.QtdAssinantes ?? 0) === 0;
    }

    /** Gratuito com "Mostrar na landing" desligado: ninguém consegue criar conta de fotógrafo pelo site. */
    get gratuitoForaDaVitrine(): boolean {
        return this.ehGratuito && !this.form.get('PLA_MOSTRAR_LANDING')?.value;
    }

    /** Módulos liberados, na ordem do catálogo (campos de texto da vitrine). No Gratuito não há texto de vitrine (só o cadeado do menu). */
    get modulosLiberados(): ModuloCatalogoItem[] {
        return this.ehGratuito ? [] : this.catalogo.filter(m => this.modulos.includes(m.Modulo));
    }

    ngOnInit(): void {
        this.form = this._fb.group({
            PLA_NOME: ['', [Validators.required, Validators.maxLength(100)]],
            PLA_VALOR: [null as number | string | null, [valorPlanoValido]],
            PLA_RECORRENCIA: [RecorrenciaPlano.Mensal as number, [Validators.required]],
            // Plano 27: sem valor padrão no Novo (a pessoa escolhe).
            PLA_TIPO: [null as number | null, [Validators.required]],
            PLA_MOSTRAR_LANDING: [false],
            PLA_DESCRICAO: ['', [Validators.maxLength(300)]],
            PLA_ORDEM: [0 as number | null, [Validators.required, Validators.min(0), Validators.max(999), Validators.pattern(/^\d+$/)]],
            PLA_DESTAQUE: [false],
        });

        // Plano 30: trocar o tipo para Individual desmarca os módulos só do Organizador.
        this.form.get('PLA_TIPO')!.valueChanges.pipe(takeUntil(this._destroy$)).subscribe(tipo => {
            if (Number(tipo) === TipoPlano.Individual) {
                this.modulos = this.modulos.filter(m => !this.soOrganizador(m));
            }
        });

        // Reage a mudanças de rota (:id -> outro :id, ou :id -> novo) reaproveitando o componente.
        this._route.data.pipe(takeUntil(this._destroy$)).subscribe(data => {
            const d = data['data'];
            const catalogo = d?.catalogo as ModulosCatalogo | undefined;
            this.catalogo = catalogo?.Liberaveis ?? [];
            this.sempreLiberados = catalogo?.SempreLiberados ?? [];
            this.sempreLiberadosIndividual = catalogo?.SempreLiberadosIndividual ?? [];
            this.montarTextos();

            const plano = d?.plano as Plano | null | undefined;
            this.plano = plano ?? undefined;
            // Plano 30: linhas antigas de módulos só do Organizador num plano Individual (ou Gratuito) são ignoradas e nunca reenviadas.
            const individualCarregado = !!plano?.PlanoGratuito || plano?.PLA_TIPO === TipoPlano.Individual;
            this.modulos = (plano?.Modulos ?? []).map(m => m.PLM_MODULO)
                .filter(m => !individualCarregado || !this.soOrganizador(m)).sort((a, b) => a - b);
            this.form.reset({
                PLA_NOME: plano?.PLA_NOME ?? '',
                PLA_VALOR: plano ? plano.PLA_VALOR : null,
                PLA_RECORRENCIA: plano?.PLA_RECORRENCIA ?? RecorrenciaPlano.Mensal,
                PLA_TIPO: plano?.PLA_TIPO || null,
                PLA_MOSTRAR_LANDING: plano?.PLA_MOSTRAR_LANDING ?? false,
                PLA_DESCRICAO: plano?.PLA_DESCRICAO ?? '',
                PLA_ORDEM: plano?.PLA_ORDEM ?? 0,
                PLA_DESTAQUE: plano?.PLA_DESTAQUE ?? false,
            });
            (plano?.Modulos ?? []).forEach(m => this.textos.get(String(m.PLM_MODULO))?.setValue(m.PLM_TEXTO_LANDING ?? ''));
            this.aplicarTravas(plano);
            this.vitrineAberta = false;
            this._title.setTitle(plano ? `Plano: ${plano.PLA_NOME}` : 'Novo plano');
        });
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
    }

    aoMudarModulos(lista: number[]): void {
        this.modulos = lista;
    }

    /** Plano 30: o módulo do catálogo é só do Organizador. */
    private soOrganizador(modulo: number): boolean {
        return this.catalogo.some(c => c.Modulo === modulo && c.SoOrganizador);
    }

    alternarVitrine(): void {
        this.vitrineAberta = !this.vitrineAberta;
    }

    controleTexto(modulo: number): FormControl<string | null> {
        return this.textos.get(String(modulo)) as FormControl<string | null>;
    }

    salvar(): void {
        if (this.salvando) {
            return;
        }
        // Espaços não contam: o nome é aparado antes de validar (a API também faz Trim).
        const nome = (this.form.get('PLA_NOME')?.value ?? '').trim();
        this.form.get('PLA_NOME')?.setValue(nome);
        const textosInvalidos = this.modulosLiberados.some(m => this.controleTexto(m.Modulo)?.invalid);
        if (this.form.invalid || textosInvalidos) {
            this.form.markAllAsTouched();
            this.textos.markAllAsTouched();
            // Erro só nos campos da vitrine: abre a seção para a pessoa ver.
            const erroNaVitrine = textosInvalidos || ['PLA_DESCRICAO', 'PLA_ORDEM'].some(c => this.form.get(c)?.invalid);
            if (erroNaVitrine) {
                this.vitrineAberta = true;
            }
            this._snackBar.open('Verifique os campos destacados em vermelho antes de salvar.', 'X', { duration: 5000 });
            return;
        }

        const v = this.form.getRawValue();
        const body: Plano = {
            Id: this.plano?.Id ?? null,
            PLA_NOME: nome,
            // Gratuito: sempre 0 (a API recusa valor maior que zero).
            PLA_VALOR: this.ehGratuito ? 0 : (lerValor(v.PLA_VALOR) ?? 0),
            PLA_RECORRENCIA: Number(v.PLA_RECORRENCIA),
            // Gratuito: sempre Individual (a API recusa outro tipo); o controle travado entra no getRawValue.
            PLA_TIPO: this.ehGratuito ? TipoPlano.Individual : Number(v.PLA_TIPO),
            PLA_MOSTRAR_LANDING: !!v.PLA_MOSTRAR_LANDING,
            PLA_DESCRICAO: (v.PLA_DESCRICAO ?? '').trim() || null,
            PLA_ORDEM: Number(v.PLA_ORDEM ?? 0),
            PLA_DESTAQUE: !!v.PLA_DESTAQUE,
            // Gratuito (plano 27): os módulos marcados vão para o menu com cadeado; não há texto de vitrine (sempre null).
            // Plano 30: Individual (inclusive Gratuito) nunca envia módulo só do Organizador.
            Modulos: this.modulos.filter(m => !(this.tipoIndividual && this.soOrganizador(m))).map(m => ({
                PLM_MODULO: m,
                PLM_TEXTO_LANDING: this.ehGratuito ? null : ((this.controleTexto(m)?.value ?? '').trim() || null),
            })),
        };

        this.salvando = true;
        const chamada = body.Id ? this._service.Update(body) : this._service.Add({ ...body, Id: null });
        chamada.subscribe({
            next: () => {
                this.salvando = false;
                this._snackBar.open('Plano salvo com sucesso.', 'X', { duration: 4000 });
                this._service.NotificarAlteracao();
                this.voltar();
            },
            error: error => {
                this.salvando = false;
                this._snackBar.open(mensagemErro(error, 'Não foi possível salvar o plano.'), 'X', { duration: 6000 });
            },
        });
    }

    inativar(): void {
        this.executar(this._acoes.inativar(this.plano!));
    }

    ativar(): void {
        this.executar(this._acoes.ativar(this.plano!));
    }

    excluir(): void {
        if (this.acaoEmAndamento || !this.plano?.Id) {
            return;
        }
        this.acaoEmAndamento = true;
        this._acoes.excluir(this.plano).subscribe({
            next: () => {
                this.acaoEmAndamento = false;
                this.voltar();
            },
            error: () => (this.acaoEmAndamento = false),
            complete: () => (this.acaoEmAndamento = false),
        });
    }

    erro(nome: string): string {
        const e = this.form.get(nome)?.errors;
        if (!e) { return ''; }
        if (e['required']) {
            if (nome === 'PLA_VALOR') { return 'Informe o valor (pode ser 0,00).'; }
            return nome === 'PLA_TIPO' ? 'Escolha o tipo do plano.' : 'Campo obrigatório.';
        }
        if (e['valorInvalido']) { return 'Valor inválido.'; }
        if (e['valorMaximo']) { return 'O valor máximo é R$ 99.999.999,99.'; }
        if (e['min'] || e['max'] || e['pattern']) { return 'Informe um número de 0 a 999.'; }
        if (e['maxlength']) { return `Máximo de ${e['maxlength'].requiredLength} caracteres.`; }
        return 'Valor inválido.';
    }

    erroTexto(modulo: number): string {
        const e = this.controleTexto(modulo)?.errors;
        if (e?.['maxlength']) { return `Máximo de ${e['maxlength'].requiredLength} caracteres.`; }
        return e ? 'Valor inválido.' : '';
    }

    voltar(): void {
        this._router.navigate(['../'], { relativeTo: this._route });
    }

    // Plano 26: Gratuito = valor travado em 0 (plano 27: e tipo travado em Individual); plano do autocadastro = "Mostrar na landing" marcado e travado. Os controles
    // desabilitados entram no getRawValue do salvar. Outro plano (ou o Novo) volta tudo ao normal.
    private aplicarTravas(plano: Plano | null | undefined): void {
        const valor = this.form.get('PLA_VALOR')!;
        if (plano?.PlanoGratuito) {
            valor.setValue(0, { emitEvent: false });
            valor.disable({ emitEvent: false });
        } else {
            valor.enable({ emitEvent: false });
        }
        const tipo = this.form.get('PLA_TIPO')!;
        if (plano?.PlanoGratuito) {
            tipo.setValue(TipoPlano.Individual, { emitEvent: false });
            tipo.disable({ emitEvent: false });
        } else if (plano?.PadraoAutocadastro) {
            // Plano 30: o plano do autocadastro é sempre Organizador (a API recusa outro tipo).
            tipo.setValue(TipoPlano.Organizador, { emitEvent: false });
            tipo.disable({ emitEvent: false });
        } else {
            tipo.enable({ emitEvent: false });
        }
        const vitrine = this.form.get('PLA_MOSTRAR_LANDING')!;
        if (plano?.PadraoAutocadastro) {
            vitrine.setValue(true, { emitEvent: false });
            vitrine.disable({ emitEvent: false });
        } else {
            vitrine.enable({ emitEvent: false });
        }
    }

    // Um controle de texto por módulo do catálogo (módulo desligado guarda o texto digitado, mas não é enviado).
    private montarTextos(): void {
        Object.keys(this.textos.controls).forEach(k => this.textos.removeControl(k));
        this.catalogo.forEach(m => this.textos.addControl(String(m.Modulo), new FormControl<string | null>('', [Validators.maxLength(150)])));
    }

    // Inativar/Ativar: atualiza só o selo e os botões (o formulário não é repopulado, para não perder edições em andamento).
    private executar(acao: Observable<Plano>): void {
        if (this.acaoEmAndamento || !this.plano?.Id) {
            return;
        }
        this.acaoEmAndamento = true;
        acao.subscribe({
            next: atualizado => {
                this.plano = { ...this.plano!, PLA_ATIVO: atualizado.PLA_ATIVO, QtdAssinantes: atualizado.QtdAssinantes };
                this.acaoEmAndamento = false;
            },
            error: () => (this.acaoEmAndamento = false),
            complete: () => (this.acaoEmAndamento = false),
        });
    }
}
