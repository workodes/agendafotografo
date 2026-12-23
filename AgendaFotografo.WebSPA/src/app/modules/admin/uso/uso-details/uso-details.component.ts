import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { AtividadeConta, AtividadeLinhaItem } from 'app/models/DTOs/responses/AtividadeConta';
import { SITUACAO_USO_COR, SITUACAO_USO_ROTULO } from 'app/models/enums/SituacaoUso';
import { TIPO_ATIVIDADE_ICONE, TIPO_ATIVIDADE_ICONE_PADRAO, TIPO_ATIVIDADE_ROTULO } from 'app/models/enums/TipoAtividade';
import { TIPO_CONTA_USO_COR, TIPO_CONTA_USO_ROTULO, TipoContaUso } from 'app/models/enums/TipoContaUso';
import { diaSemana, formatarData, hojeIso } from 'app/utils/data-evento';
import { diaDoIso, diasDesde, formatarDataHora, horaDoIso, textoCandidatura, textoHa } from 'app/utils/uso-conta';

/** Um dia da linha do tempo, com as ações dele (da mais recente para a mais antiga). */
interface DiaLinha {
    dia: string;
    titulo: string;
    itens: AtividadeLinhaItem[];
}

// Ficha da conta (Admin, plano 29), no MatDrawer: cabeçalho com os números e a linha do tempo das ações, agrupada por dia.
// Só mostra tipo, data/hora e nome do evento; nunca documento, telefone, login nem financeiro.
@Component({
    standalone: true,
    selector: 'uso-details',
    templateUrl: './uso-details.component.html',
    host: { class: 'flex flex-col flex-auto min-h-0 h-full w-full px-4 sm:px-6 md:px-8 pb-6' },
    imports: [CommonModule, RouterModule, MatButtonModule, MatIconModule],
})
export class UsoDetailsComponent implements OnInit, OnDestroy {
    conta?: AtividadeConta;
    dias: DiaLinha[] = [];

    readonly tipoRotulo = TIPO_CONTA_USO_ROTULO;
    readonly tipoCor = TIPO_CONTA_USO_COR;
    readonly situacaoRotulo = SITUACAO_USO_ROTULO;
    readonly situacaoCor = SITUACAO_USO_COR;
    readonly atividadeRotulo = TIPO_ATIVIDADE_ROTULO;
    readonly atividadeIcone = TIPO_ATIVIDADE_ICONE;
    readonly iconePadrao = TIPO_ATIVIDADE_ICONE_PADRAO;
    readonly formatarData = formatarData;
    readonly horaDoIso = horaDoIso;

    private readonly _hoje = hojeIso();
    private _destroy$ = new Subject<void>();

    constructor(private _route: ActivatedRoute, private _router: Router) { }

    ngOnInit(): void {
        // Reage a mudança de :id reaproveitando o componente.
        this._route.data.pipe(takeUntil(this._destroy$)).subscribe(data => {
            this.conta = data['data']?.conta as AtividadeConta | undefined;
            this.dias = this.agrupar(this.conta?.Linha ?? []);
        });
    }

    ngOnDestroy(): void {
        this._destroy$.next();
        this._destroy$.complete();
    }

    get ehGratuito(): boolean {
        return this.conta?.TipoConta === TipoContaUso.Gratuito;
    }

    /** "há 3 dias · Editou o evento" (ou "Sem ação registrada"). */
    get ultimaAcao(): string {
        const c = this.conta;
        if (!c?.UltimaAcaoEm) {
            return 'Sem ação registrada';
        }
        const rotulo = c.UltimaAcaoTipo ? this.atividadeRotulo[c.UltimaAcaoTipo] : '';
        return `${textoHa(diasDesde(c.UltimaAcaoEm, this._hoje))}${rotulo ? ' · ' + rotulo : ''}`;
    }

    get ultimaAcaoDataHora(): string {
        return formatarDataHora(this.conta?.UltimaAcaoEm);
    }

    /** Texto neutro da conta Gratuito (que não tem selo). */
    get textoGratuito(): string {
        return textoCandidatura(this.conta?.UltimaAcaoEm, this._hoje);
    }

    icone(tipo: number): string {
        return this.atividadeIcone[tipo] ?? this.iconePadrao;
    }

    voltar(): void {
        this._router.navigate(['../'], { relativeTo: this._route });
    }

    private agrupar(linha: AtividadeLinhaItem[]): DiaLinha[] {
        const grupos: DiaLinha[] = [];
        for (const item of linha) {
            const dia = diaDoIso(item.Quando);
            let g = grupos.find(x => x.dia === dia);
            if (!g) {
                g = { dia, titulo: this.tituloDia(dia), itens: [] };
                grupos.push(g);
            }
            g.itens.push(item);
        }
        return grupos;
    }

    /** "Hoje · 09/12/2026", "Ontem · 08/12/2026" ou "segunda-feira · 07/12/2026". */
    private tituloDia(dia: string): string {
        if (!dia) {
            return 'Sem data';
        }
        const dias = diasDesde(dia, this._hoje);
        const prefixo = dias === 0 ? 'Hoje' : dias === 1 ? 'Ontem' : diaSemana(dia);
        return `${prefixo} · ${formatarData(dia)}`;
    }
}
