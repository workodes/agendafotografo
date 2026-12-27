import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { AssinarModel } from 'app/models/DTOs/requests/AssinarModel';
import { AssinarResponse } from 'app/models/DTOs/responses/AssinarResponse';
import { SituacaoAssinatura } from 'app/models/DTOs/responses/SituacaoAssinatura';
import { environment } from 'environments/environment';
import { Observable } from 'rxjs';

// Assinatura da própria conta (planos 32 e 33; api/Assinatura/*, só o Assinante). Erros são 400 ou 429 em texto pronto.
@Injectable({ providedIn: 'root' })
export class AssinaturaService {
    private readonly _headers = new HttpHeaders({ 'Content-Type': 'application/json' });

    constructor(private _httpClient: HttpClient) { }

    Situacao(): Observable<SituacaoAssinatura> {
        return this._httpClient.get<SituacaoAssinatura>(environment.Assinatura.situacao);
    }

    // Pode demorar: a API consulta o Asaas várias vezes (prazo total de até cerca de 2 minutos).
    Assinar(model: AssinarModel): Observable<AssinarResponse> {
        return this._httpClient.post<AssinarResponse>(environment.Assinatura.assinar, model, { headers: this._headers });
    }

    Conferir(): Observable<SituacaoAssinatura> {
        return this._httpClient.post<SituacaoAssinatura>(environment.Assinatura.conferir, null);
    }
}
