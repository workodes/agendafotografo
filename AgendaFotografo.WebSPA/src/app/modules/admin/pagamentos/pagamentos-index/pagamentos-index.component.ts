import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { AsaasAviso } from 'app/models/DTOs/responses/AsaasAviso';
import { AsaasStatus } from 'app/models/DTOs/responses/AsaasStatus';
import { AMBIENTE_ASAAS_ROTULO } from 'app/models/enums/AmbienteAsaas';
import { SITUACAO_ASAAS_COR, SITUACAO_ASAAS_ROTULO } from 'app/models/enums/SituacaoAsaas';
import { SITUACAO_AVISO_ROTULO } from 'app/models/enums/SituacaoAviso';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { AsaasService } from 'app/services/asaas.service';
import { mensagemErro } from 'app/utils/mensagem-erro';

// Pagamentos (Admin, planos 31 e 37): conexão com o Asaas, estado dos avisos e do bloqueio e os avisos com erro. Só leitura; a chave é
// configurada no servidor. As duas consultas são independentes: a falha de uma não esconde a outra.
@Component({
    standalone: true,
    selector: 'pagamentos-index',
    templateUrl: './pagamentos-index.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    imports: [CommonModule, MatButtonModule, MatIconModule, MatProgressSpinnerModule, RouterLink, PaginaCabecalhoComponent],
})
export class PagamentosIndexComponent implements OnInit, OnDestroy {
    readonly situacaoRotulo = SITUACAO_ASAAS_ROTULO;
    readonly situacaoCor = SITUACAO_ASAAS_COR;
    readonly ambienteRotulo = AMBIENTE_ASAAS_ROTULO;
    readonly avisoRotulo = SITUACAO_AVISO_ROTULO;

    status?: AsaasStatus;
    loading = false;
    textoErro = '';

    /** undefined = ainda não carregou (ou falhou). */
    avisos?: AsaasAviso[];
    carregandoAvisos = false;
    erroAvisos = '';

    private _requisicao?: Subscription;
    private _requisicaoAvisos?: Subscription;

    constructor(
        private _service: AsaasService,
        private _title: Title,
    ) { }

    ngOnInit(): void {
        this._title.setTitle('Pagamentos');
        this.atualizar();
    }

    ngOnDestroy(): void {
        this._requisicao?.unsubscribe();
        this._requisicaoAvisos?.unsubscribe();
    }

    atualizar(): void {
        this.verificar();
        this.carregarAvisos();
    }

    carregarAvisos(): void {
        this.carregandoAvisos = true;
        this.erroAvisos = '';
        this.avisos = undefined;
        this._requisicaoAvisos?.unsubscribe();
        this._requisicaoAvisos = this._service.Avisos().subscribe({
            next: avisos => {
                this.avisos = avisos ?? [];
                this.carregandoAvisos = false;
            },
            error: error => {
                this.erroAvisos = mensagemErro(error, 'Não foi possível carregar os avisos.');
                this.carregandoAvisos = false;
            },
        });
    }

    verificar(): void {
        this.loading = true;
        this.textoErro = '';
        this.status = undefined;
        this._requisicao?.unsubscribe();
        this._requisicao = this._service.Status().subscribe({
            next: status => {
                this.status = status;
                this.loading = false;
            },
            error: error => {
                this.textoErro = mensagemErro(error, 'Não foi possível verificar a conexão.');
                this.loading = false;
            },
        });
    }
}
