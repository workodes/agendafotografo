import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { AsaasAviso } from 'app/models/DTOs/responses/AsaasAviso';
import { AsaasStatus } from 'app/models/DTOs/responses/AsaasStatus';
import { environment } from 'environments/environment';
import { Observable } from 'rxjs';

// Conexão com o Asaas (plano 31; api/Asaas/*, só o Admin). A chave fica só no servidor: nunca trafega pelo SPA.
@Injectable({ providedIn: 'root' })
export class AsaasService {
    constructor(private _httpClient: HttpClient) { }

    // Responde 200 mesmo quando o Asaas recusa a chave; pode levar até 10 s. Erro inesperado = 400 em texto.
    Status(): Observable<AsaasStatus> {
        return this._httpClient.get<AsaasStatus>(environment.Asaas.status);
    }

    /** Plano 37: avisos com erro ou pendentes (30 dias, no máximo 50, do mais novo para o mais antigo). */
    Avisos(): Observable<AsaasAviso[]> {
        return this._httpClient.get<AsaasAviso[]>(environment.Asaas.avisos);
    }
}
