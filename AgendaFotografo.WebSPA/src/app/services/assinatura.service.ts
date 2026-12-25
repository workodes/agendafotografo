import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { PrepararClienteModel } from 'app/models/DTOs/requests/PrepararClienteModel';
import { PrepararClienteResponse } from 'app/models/DTOs/responses/PrepararClienteResponse';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { environment } from 'environments/environment';
import { Observable } from 'rxjs';

// Assinatura da própria conta (plano 32; api/Assinatura/*, só o Assinante). Erros são 400 em texto pronto.
@Injectable({ providedIn: 'root' })
export class AssinaturaService {
    private readonly _headers = new HttpHeaders({ 'Content-Type': 'application/json' });

    constructor(private _httpClient: HttpClient) { }

    Situacao(): Observable<SituacaoAssinatura> {
        return this._httpClient.get<SituacaoAssinatura>(environment.Assinatura.situacao);
    }

    // Pode demorar: a API espera até 10 s pela vez da conta e faz chamadas de até 15 s cada.
    PrepararCliente(model: PrepararClienteModel): Observable<PrepararClienteResponse> {
        return this._httpClient.post<PrepararClienteResponse>(environment.Assinatura.prepararCliente, model, { headers: this._headers });
    }
}
