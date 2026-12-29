import { Injectable, inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { FuseConfirmationService } from '@fuse/services/confirmation';
import { EMPTY, Observable, catchError, defer, filter, finalize, map, of, switchMap, tap } from 'rxjs';
import { Assinante } from 'app/models/entities/Assinante';
import { StatusAssinatura } from 'app/models/enums/StatusAssinatura';
import { AssinanteService } from 'app/services/assinante.service';
import {
    AcaoComCancelamento, DadosCancelamentoAdmin, MSG_ASSINATURA_ATIVA, assinaturaVigente, textoCancelamentoAdmin,
} from 'app/utils/assinatura-admin';
import { mensagemErro } from 'app/utils/mensagem-erro';
import {
    ALTERAR_PLANO_DIALOG_CONFIG, AlterarPlanoDialogComponent, AlterarPlanoDialogData, AlterarPlanoDialogResultado,
} from './alterar-plano-dialog/alterar-plano-dialog.component';
import { abrirSenhaTemporaria } from './senha-temporaria-dialog/senha-temporaria-dialog.component';

const ERRO_CANCELAMENTO = 'Não foi possível confirmar o cancelamento. Confira a assinatura antes de repetir.';

interface AssinanteRef {
    Id: string;
    ASS_NOME: string;
    ASS_EMAIL: string;
}

/** Plano 37: o que as ações precisam saber da assinatura (serve para a linha da lista e para a ficha). */
export interface ContaComAssinatura extends DadosCancelamentoAdmin {
    Id: string;
    AssinaturaStatus?: StatusAssinatura | null;
}

interface AcaoProtegida {
    tipo: AcaoComCancelamento;
    titulo: string;
    icone: string;
    /** Completa "A assinatura foi cancelada, mas ...". */
    falta: string;
    erroPadrao: string;
    acao: () => Observable<Assinante>;
    /** Confirmação de quando não há assinatura para cancelar. */
    confirmacao?: () => Observable<unknown>;
}

// Ações de linha/ficha compartilhadas pela lista e pela ficha: confirmam, chamam a API, avisam e
// notificam a lista. Cada método emite no máximo UMA vez (o assinante atualizado). Na falha de uma ação que já cancelou a assinatura
// (plano 37), emite a ficha relida, para a tela não continuar mostrando a assinatura.
@Injectable({ providedIn: 'root' })
export class AssinanteAcoesService {
    private _service = inject(AssinanteService);
    private _confirmacao = inject(FuseConfirmationService);
    private _dialog = inject(MatDialog);
    private _snackBar = inject(MatSnackBar);
    /** Contas com ação em andamento: um segundo clique não envia de novo. */
    private _ocupadas = new Set<string>();

    bloquear(a: AssinanteRef & ContaComAssinatura): Observable<Assinante> {
        return this.executarComAssinatura(a, {
            tipo: 'bloquear',
            titulo: 'Bloquear assinante',
            icone: 'heroicons_outline:no-symbol',
            falta: 'o bloqueio não foi feito',
            erroPadrao: 'Não foi possível bloquear o assinante.',
            acao: () => this._service.Inativar(a.Id).pipe(tap(() => this.sucesso('Assinante bloqueado.'))),
            confirmacao: () => this.confirmar(
                'Bloquear assinante',
                `Bloquear ${escapar(a.ASS_NOME)}? Ele perde o acesso na hora e não consegue entrar até ser reativado.`,
                'Bloquear', 'warn', 'heroicons_outline:no-symbol',
            ),
        });
    }

    reativar(a: AssinanteRef): Observable<Assinante> {
        return this.confirmar(
            'Reativar assinante',
            `Reativar ${escapar(a.ASS_NOME)}?`,
            'Reativar', 'primary', 'heroicons_outline:check-circle',
        ).pipe(
            switchMap(() => this._service.Ativar(a.Id).pipe(this.tratarErro<Assinante>('Não foi possível reativar o assinante.'))),
            tap(() => this.sucesso('Assinante reativado.')),
        );
    }

    // Gera a nova senha temporária e a mostra no modal (uma única vez). Emite o assinante sem a senha.
    redefinirAcesso(a: AssinanteRef): Observable<Assinante> {
        return this.confirmar(
            'Redefinir acesso',
            `Redefinir o acesso de ${escapar(a.ASS_NOME)}? Uma nova senha temporária será gerada e a atual deixa de valer.`,
            'Redefinir', 'primary', 'heroicons_outline:key',
        ).pipe(
            switchMap(() => this._service.RedefinirAcesso(a.Id).pipe(this.tratarErro('Não foi possível redefinir o acesso.'))),
            tap(resp => {
                this._service.NotificarAlteracao();
                abrirSenhaTemporaria(this._dialog, resp.Assinante.ASS_NOME, resp.Assinante.ASS_EMAIL, resp.SenhaTemporaria);
            }),
            map(resp => resp.Assinante),
        );
    }

    // Plano 24: abre o diálogo "Alterar plano" (ele mesmo confirma, cancela a assinatura se preciso, chama a API, avisa e notifica a lista).
    alterarPlano(a: AlterarPlanoDialogData): Observable<Assinante> {
        return this._dialog.open<AlterarPlanoDialogComponent, AlterarPlanoDialogData, AlterarPlanoDialogResultado>(AlterarPlanoDialogComponent, {
            ...ALTERAR_PLANO_DIALOG_CONFIG,
            data: {
                Id: a.Id,
                ASS_NOME: a.ASS_NOME,
                ASS_TIPO: a.ASS_TIPO,
                ASS_PLANO_ID: a.ASS_PLANO_ID ?? null,
                PlanoNome: a.PlanoNome ?? null,
                ASS_CPF_CNPJ: a.ASS_CPF_CNPJ ?? null,
                ASS_TESTE_ATE: a.ASS_TESTE_ATE ?? null,
                AssinaturaStatus: a.AssinaturaStatus ?? null,
                AssinaturaPagoAte: a.AssinaturaPagoAte ?? null,
            },
        }).afterClosed().pipe(
            filter((r): r is AlterarPlanoDialogResultado => !!r),
            switchMap(r => {
                if ('FaltouAlterar' in r) {
                    return this.falhaDepoisDoCancelamento(a.Id, 'o plano não foi alterado', r.FaltouAlterar);
                }
                return 'FalhouCancelar' in r ? this.falhaNoCancelamento(a.Id, r.FalhouCancelar) : of(r);
            }),
        );
    }

    /** Plano 37: cancela a assinatura (botão da ficha), sem outra ação. */
    cancelarAssinatura(a: ContaComAssinatura): Observable<Assinante> {
        return this.exclusivo(a.Id, this.confirmar(
            'Cancelar assinatura', textoCancelamentoAdmin(a, 'cancelar'),
            'Cancelar assinatura', 'warn', 'heroicons_outline:x-circle', 'Voltar',
        ).pipe(
            switchMap(() => this._service.CancelarAssinatura(a.Id).pipe(
                tap(() => this.sucesso('Assinatura cancelada.')),
                catchError(error => this.falhaNoCancelamento(a.Id, mensagemErro(error, ERRO_CANCELAMENTO))),
            )),
        ));
    }

    /**
     * Plano 37: confere a conta no Asaas. A API pode responder 200 sem ter conferido tudo (leitura das cobranças falhou); só a data da
     * última conferência diz se deu certo. Ela é relida antes, porque a ficha aberta pode estar velha. A falha também pode ter gravado
     * uma pendência: relê a ficha.
     */
    conferirAssinatura(ficha: Assinante): Observable<Assinante> {
        const id = ficha.Id!;
        return this.exclusivo(id, this._service.Get(id).pipe(
            catchError(() => of(ficha)),
            switchMap(antes => this._service.ConferirAssinatura(id).pipe(
                tap(depois => {
                    this._service.NotificarAlteracao();
                    const [mensagem, duracao] = resultadoDaConferencia(antes, depois);
                    this._snackBar.open(mensagem, 'X', { duration: duracao });
                }),
                catchError(error => {
                    this.avisarErro(error, 'Não foi possível conferir a assinatura.');
                    this._service.NotificarAlteracao();
                    return this.reler(id);
                }),
            )),
        ));
    }

    /** Plano 37, "Sem prazo" na ficha (e qualquer outro salvar): o `salvar` já traz o próprio aviso de sucesso. */
    salvarFicha(a: ContaComAssinatura, salvar: () => Observable<Assinante>): Observable<Assinante> {
        return this.executarComAssinatura(a, {
            tipo: 'semPrazo',
            titulo: 'Deixar sem prazo',
            icone: 'heroicons_outline:exclamation-triangle',
            falta: 'a conta não ficou sem prazo (a ficha não foi salva)',
            erroPadrao: 'Não foi possível salvar o assinante.',
            acao: salvar,
        });
    }

    /**
     * Ação que a API recusa em conta com assinatura vigente. Um passo só: o diálogo avisa, cancela e executa. Se a tela estava
     * desatualizada e a API recusar, relê a conta e oferece o mesmo passo.
     */
    private executarComAssinatura(conta: ContaComAssinatura, p: AcaoProtegida): Observable<Assinante> {
        const cancelarEContinuar = (c: ContaComAssinatura): Observable<Assinante> => this.confirmar(
            p.titulo, `Esta conta tem uma assinatura ativa. ${textoCancelamentoAdmin(c, p.tipo)}`,
            'Cancelar a assinatura e continuar', 'warn', p.icone, 'Voltar',
        ).pipe(
            switchMap(() => this._service.CancelarAssinatura(c.Id).pipe(
                switchMap(() => p.acao().pipe(catchError(error => this.falhaDepoisDoCancelamento(c.Id, p.falta, mensagemErro(error, p.erroPadrao))))),
                // Só o erro do cancelamento chega aqui: a segunda ação não é tentada.
                catchError(error => this.falhaNoCancelamento(c.Id, mensagemErro(error, ERRO_CANCELAMENTO))),
            )),
        );

        const direto = (p.confirmacao?.() ?? of(null)).pipe(
            switchMap(() => p.acao().pipe(catchError(error => {
                if (error?.error === MSG_ASSINATURA_ATIVA) {
                    return this._service.Get(conta.Id).pipe(catchError(() => of(conta)), switchMap(cancelarEContinuar));
                }
                this.avisarErro(error, p.erroPadrao);
                return EMPTY;
            }))),
        );

        return this.exclusivo(conta.Id, assinaturaVigente(conta.AssinaturaStatus) ? cancelarEContinuar(conta) : direto);
    }

    /** A assinatura já foi cancelada e a segunda parte falhou: diz o que falta, num diálogo (um aviso rápido passaria despercebido). */
    private falhaDepoisDoCancelamento(id: string, falta: string, erro: string): Observable<Assinante> {
        this._service.NotificarAlteracao();
        this._confirmacao.open({
            title: 'Falta repetir a ação',
            message: `A assinatura foi cancelada, mas ${falta}. Motivo: ${escapar(erro)} Repita a ação.`,
            icon: { show: true, name: 'heroicons_outline:exclamation-triangle', color: 'warn' },
            actions: { cancel: { show: false }, confirm: { label: 'Entendi', color: 'primary' } },
            dismissible: false,
        });
        return this.reler(id);
    }

    /**
     * O cancelamento respondeu com erro, mas a assinatura pode ter sido cancelada mesmo assim (ex.: o fechamento do Checkout não foi
     * confirmado): mostra o texto da API, sem afirmar que nada mudou, e relê a lista e a ficha.
     */
    private falhaNoCancelamento(id: string, erro: string): Observable<Assinante> {
        this._snackBar.open(erro, 'X', { duration: 10000 });
        this._service.NotificarAlteracao();
        return this.reler(id);
    }

    private reler(id: string): Observable<Assinante> {
        return this._service.Get(id).pipe(catchError(() => EMPTY));
    }

    private exclusivo<T>(id: string, fluxo: Observable<T>): Observable<T> {
        return defer(() => {
            if (this._ocupadas.has(id)) {
                return EMPTY;
            }
            this._ocupadas.add(id);
            return fluxo.pipe(finalize(() => this._ocupadas.delete(id)));
        });
    }

    private sucesso(mensagem: string): void {
        this._service.NotificarAlteracao();
        this._snackBar.open(mensagem, 'X', { duration: 4000 });
    }

    private avisarErro(error: unknown, padrao: string): void {
        this._snackBar.open(mensagemErro(error, padrao), 'X', { duration: 8000 });
    }

    private tratarErro<T>(padrao: string) {
        return catchError<T, Observable<never>>(error => {
            this.avisarErro(error, padrao);
            return EMPTY;
        });
    }

    private confirmar(title: string, message: string, rotuloOk: string, cor: 'primary' | 'warn', icone: string,
        rotuloVoltar = 'Cancelar'): Observable<string> {
        // defer: o diálogo só abre quando o fluxo é assinado (montar o fluxo não pode abrir nada).
        return defer(() => this._confirmacao.open({
            title,
            message,
            icon: { show: true, name: icone, color: cor },
            actions: { cancel: { label: rotuloVoltar }, confirm: { label: rotuloOk, color: cor } },
            dismissible: true,
        }).afterClosed()).pipe(filter(r => r === 'confirmed'));
    }
}

/** Aviso e duração: a conferência só vale se a data avançou. Conta sem assinatura registrada não tem data para avançar. */
function resultadoDaConferencia(antes: Assinante, depois: Assinante): [string, number] {
    const quando = (a: Assinante): number => (a.AssinaturaConferidaEm ? Date.parse(a.AssinaturaConferidaEm) : 0);
    if (quando(depois) > quando(antes)) {
        return ['Assinatura conferida.', 4000];
    }
    if (!depois.AssinaturaStatus && !depois.AssinaturaConferidaEm) {
        return ['Não há assinatura registrada nesta conta para conferir.', 6000];
    }
    return ['Não foi possível conferir tudo agora. Tente de novo em alguns minutos.', 10000];
}

// A mensagem do diálogo do Fuse é HTML: o que vem de fora (nome, texto da API) entra escapado.
function escapar(texto: string): string {
    return (texto ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}
