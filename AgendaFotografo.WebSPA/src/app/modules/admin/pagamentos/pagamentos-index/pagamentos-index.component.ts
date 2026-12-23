import { CommonModule } from '@angular/common';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Title } from '@angular/platform-browser';
import { Subscription } from 'rxjs';
import { AsaasStatus } from 'app/models/DTOs/responses/AsaasStatus';
import { AMBIENTE_ASAAS_ROTULO } from 'app/models/enums/AmbienteAsaas';
import { SITUACAO_ASAAS_COR, SITUACAO_ASAAS_ROTULO } from 'app/models/enums/SituacaoAsaas';
import { PaginaCabecalhoComponent } from 'app/modules/shared/components/pagina-cabecalho/pagina-cabecalho.component';
import { AsaasService } from 'app/services/asaas.service';
import { mensagemErro } from 'app/utils/mensagem-erro';

// Pagamentos (Admin, plano 31): mostra se a API consegue se conectar ao Asaas. Só leitura; a chave é configurada no servidor.
@Component({
    standalone: true,
    selector: 'pagamentos-index',
    templateUrl: './pagamentos-index.component.html',
    host: { class: 'flex flex-col flex-auto w-full min-w-0 min-h-0' },
    imports: [CommonModule, MatButtonModule, MatIconModule, MatProgressSpinnerModule, PaginaCabecalhoComponent],
})
export class PagamentosIndexComponent implements OnInit, OnDestroy {
    readonly situacaoRotulo = SITUACAO_ASAAS_ROTULO;
    readonly situacaoCor = SITUACAO_ASAAS_COR;
    readonly ambienteRotulo = AMBIENTE_ASAAS_ROTULO;

    status?: AsaasStatus;
    loading = false;
    textoErro = '';

    private _requisicao?: Subscription;

    constructor(
        private _service: AsaasService,
        private _title: Title,
    ) { }

    ngOnInit(): void {
        this._title.setTitle('Pagamentos');
        this.verificar();
    }

    ngOnDestroy(): void {
        this._requisicao?.unsubscribe();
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
