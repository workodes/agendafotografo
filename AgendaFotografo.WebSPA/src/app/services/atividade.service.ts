import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { AtividadeFiltro } from 'app/models/DTOs/filters/AtividadeFiltro';
import { AtividadeConta } from 'app/models/DTOs/responses/AtividadeConta';
import { AtividadeListItem } from 'app/models/DTOs/responses/AtividadeListItem';
import { AtividadeResumo } from 'app/models/DTOs/responses/AtividadeResumo';
import { PaginatedResponse } from 'app/models/PaginatedResponse';
import { environment } from 'environments/environment';
import { Observable } from 'rxjs';

// Uso das contas (plano 29; api/Atividade/*, só o Admin). Erros da API vêm em texto (ex.: 400 "Filtro inválido", 404 "Conta não encontrada").
@Injectable({ providedIn: 'root' })
export class AtividadeService {
    constructor(private _httpClient: HttpClient) { }

    // Cartões por tipo de conta e as 8 semanas do gráfico.
    Resumo(): Observable<AtividadeResumo> {
        return this._httpClient.get<AtividadeResumo>(environment.Atividade.resumo);
    }

    GetAllPaginated(filtros: AtividadeFiltro): Observable<PaginatedResponse<AtividadeListItem>> {
        let params = new HttpParams().set('page', filtros.page).set('pageSize', filtros.pageSize);
        if (filtros.busca) {
            params = params.set('busca', filtros.busca);
        }
        if (filtros.tipo) {
            params = params.set('tipo', filtros.tipo);
        }
        if (filtros.situacao) {
            params = params.set('situacao', filtros.situacao);
        }
        if (filtros.ativo) {
            params = params.set('ativo', filtros.ativo);
        }
        return this._httpClient.get<PaginatedResponse<AtividadeListItem>>(environment.Atividade.listar, { params });
    }

    // Ficha da conta com a linha do tempo das ações.
    Get(id: string): Observable<AtividadeConta> {
        return this._httpClient.get<AtividadeConta>(environment.Atividade.obter, { params: new HttpParams().set('id', id) });
    }
}
