import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { GrupoListItem } from 'app/models/DTOs/responses/GrupoListItem';
import { Opcao } from 'app/models/DTOs/responses/Opcao';
import { Grupo } from 'app/models/entities/Grupo';
import { PaginatedResponse } from 'app/models/PaginatedResponse';
import { environment } from 'environments/environment';

/** Grupos da equipe (plano 25, `api/Grupo/*`, só o Assinante com o módulo Candidaturas). */
@Injectable({ providedIn: 'root' })
export class GrupoService {
    private readonly _headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    private readonly _alterado = new Subject<void>();

    /** Emite quando um grupo é criado/atualizado/inativado/ativado (a listagem recarrega). */
    readonly alterado$ = this._alterado.asObservable();

    constructor(private _httpClient: HttpClient) { }

    // ativo: 'true' (ativos), 'false' (inativos) ou 'todos'
    GetAllPaginated(page: number, pageSize: number, busca: string, ativo: string): Observable<PaginatedResponse<GrupoListItem>> {
        let params = new HttpParams().set('page', page).set('pageSize', pageSize).set('ativo', ativo);
        if (busca) {
            params = params.set('busca', busca);
        }
        return this._httpClient.get<PaginatedResponse<GrupoListItem>>(environment.Grupo.listar, { params });
    }

    Get(id: string): Observable<Grupo> {
        return this._httpClient.get<Grupo>(environment.Grupo.obter, { params: new HttpParams().set('id', id) });
    }

    Add(grupo: Grupo): Observable<Grupo> {
        return this._httpClient.post<Grupo>(environment.Grupo.criar, grupo, { headers: this._headers });
    }

    Update(grupo: Grupo): Observable<Grupo> {
        return this._httpClient.put<Grupo>(environment.Grupo.atualizar, grupo, { headers: this._headers });
    }

    Inativar(id: string): Observable<Grupo> {
        return this._httpClient.post<Grupo>(environment.Grupo.inativar, null, { params: new HttpParams().set('id', id) });
    }

    Ativar(id: string): Observable<Grupo> {
        return this._httpClient.post<Grupo>(environment.Grupo.ativar, null, { params: new HttpParams().set('id', id) });
    }

    // Combo de grupos (seção Candidaturas da ficha). incluirId traz o grupo mesmo inativo (já liberado no evento).
    Opcoes(somenteAtivos = true, incluirId?: string | null): Observable<Opcao[]> {
        let params = new HttpParams().set('somenteAtivos', somenteAtivos);
        if (incluirId) {
            params = params.set('incluirId', incluirId);
        }
        return this._httpClient.get<Opcao[]>(environment.Grupo.opcoes, { params });
    }

    NotificarAlteracao(): void {
        this._alterado.next();
    }
}
