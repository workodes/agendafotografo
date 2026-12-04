import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiResponse } from 'app/models/ApiResponse';
import { VagaEventoModel, VagaItem } from 'app/models/DTOs/responses/VagaItem';
import { environment } from 'environments/environment';

/** Vagas de candidatura (plano 25, `api/Vaga/*`): um service para os dois perfis (Fotografo e Assinante). `id` = EventoId. */
@Injectable({ providedIn: 'root' })
export class VagaService {
    constructor(private _httpClient: HttpClient) { }

    Listar(): Observable<VagaItem[]> {
        return this._httpClient.get<VagaItem[]>(environment.Vaga.listar);
    }

    Get(eventoId: string): Observable<VagaEventoModel> {
        return this._httpClient.get<VagaEventoModel>(environment.Vaga.obter, { params: new HttpParams().set('id', eventoId) });
    }

    // Só o flyer (tipo 1). Erros chegam como Blob.
    Flyer(eventoId: string): Observable<Blob> {
        return this._httpClient.get(environment.Vaga.arquivo, {
            params: new HttpParams().set('id', eventoId).set('tipo', 1),
            responseType: 'blob',
        });
    }

    // A resposta não traz o item: quem chama recarrega a lista ou o detalhe.
    Candidatar(eventoId: string): Observable<ApiResponse> {
        return this._httpClient.post<ApiResponse>(environment.Vaga.candidatar, null, { params: new HttpParams().set('id', eventoId) });
    }

    Desistir(eventoId: string): Observable<ApiResponse> {
        return this._httpClient.delete<ApiResponse>(environment.Vaga.desistir, { params: new HttpParams().set('id', eventoId) });
    }
}
