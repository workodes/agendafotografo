import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, Subject, catchError, shareReplay, throwError } from 'rxjs';
import { ApiResponse } from 'app/models/ApiResponse';
import { ModulosCatalogo } from 'app/models/DTOs/responses/ModulosCatalogo';
import { PlanoListItem } from 'app/models/DTOs/responses/PlanoListItem';
import { PlanoOpcao } from 'app/models/DTOs/responses/PlanoOpcao';
import { VitrinePlano } from 'app/models/DTOs/responses/VitrinePlano';
import { Plano } from 'app/models/entities/Plano';
import { PaginatedResponse } from 'app/models/PaginatedResponse';
import { environment } from 'environments/environment';

// Planos e módulos liberados (api/Plano/*, plano 24; só o Admin, exceto a Vitrine, anônima, plano 26). `id` sempre na query.
@Injectable({ providedIn: 'root' })
export class PlanoService {
    private readonly _headers = new HttpHeaders({ 'Content-Type': 'application/json' });
    private readonly _alterado = new Subject<void>();

    /** Emite quando um plano é criado/atualizado/inativado/ativado/excluído (a listagem recarrega). */
    readonly alterado$ = this._alterado.asObservable();

    // Vitrine (plano 26): uma carga por página, compartilhada por quem pedir (abas Entrar/Cadastro, etapa do Google, modal).
    private _vitrine$: Observable<VitrinePlano[]> | null = null;

    constructor(private _httpClient: HttpClient) { }

    // ativo: 'todos' (padrão), 'true' (ativos) ou 'false' (inativos)
    GetAllPaginated(page: number, pageSize: number, busca: string, ativo: string): Observable<PaginatedResponse<PlanoListItem>> {
        let params = new HttpParams().set('page', page).set('pageSize', pageSize).set('ativo', ativo);
        if (busca) {
            params = params.set('busca', busca);
        }
        return this._httpClient.get<PaginatedResponse<PlanoListItem>>(environment.Plano.listar, { params });
    }

    Get(id: string): Observable<Plano> {
        return this._httpClient.get<Plano>(environment.Plano.obter, { params: new HttpParams().set('id', id) });
    }

    Add(plano: Plano): Observable<Plano> {
        return this._httpClient.post<Plano>(environment.Plano.criar, plano, { headers: this._headers });
    }

    Update(plano: Plano): Observable<Plano> {
        return this._httpClient.put<Plano>(environment.Plano.atualizar, plano, { headers: this._headers });
    }

    Inativar(id: string): Observable<Plano> {
        return this._httpClient.post<Plano>(environment.Plano.inativar, null, { params: new HttpParams().set('id', id) });
    }

    Ativar(id: string): Observable<Plano> {
        return this._httpClient.post<Plano>(environment.Plano.ativar, null, { params: new HttpParams().set('id', id) });
    }

    Delete(id: string): Observable<ApiResponse> {
        return this._httpClient.delete<ApiResponse>(environment.Plano.excluir, { params: new HttpParams().set('id', id) });
    }

    // Combo de planos (ficha do assinante). incluirId traz o plano atual mesmo inativo; incluirGratuito = false tira o
    // plano Gratuito (Novo assinante, plano 26). Ordem da API: PLA_ORDEM e nome.
    Opcoes(somenteAtivos = true, incluirId?: string | null, incluirGratuito = true): Observable<PlanoOpcao[]> {
        let params = new HttpParams().set('somenteAtivos', somenteAtivos).set('incluirGratuito', incluirGratuito);
        if (incluirId) {
            params = params.set('incluirId', incluirId);
        }
        return this._httpClient.get<PlanoOpcao[]>(environment.Plano.opcoes, { params });
    }

    /** Catálogo de módulos liberáveis e o texto dos sempre liberados. */
    Modulos(): Observable<ModulosCatalogo> {
        return this._httpClient.get<ModulosCatalogo>(environment.Plano.modulos);
    }

    /**
     * Planos da vitrine pública (GET Plano/Vitrine, anônimo; plano 26), na ordem da API.
     * A primeira chamada busca e as seguintes reaproveitam o resultado; `recarregar` força uma nova busca
     * ("Tentar de novo" e o 400 de plano indisponível). Falha não fica guardada: a próxima chamada tenta de novo.
     * A API responde `Cache-Control: public, max-age=60`; no `recarregar` vai o parâmetro `_=<agora>` para furar o cache do
     * navegador (query param e não cabeçalho, para não disparar preflight CORS no dev, onde a API está em outra origem).
     */
    Vitrine(recarregar = false): Observable<VitrinePlano[]> {
        if (!this._vitrine$ || recarregar) {
            const params = recarregar ? new HttpParams().set('_', Date.now()) : undefined;
            const carga$: Observable<VitrinePlano[]> = this._httpClient.get<VitrinePlano[]>(environment.Plano.vitrine, { params }).pipe(
                catchError(error => {
                    if (this._vitrine$ === carga$) {
                        this._vitrine$ = null;
                    }
                    return throwError(() => error);
                }),
                shareReplay({ bufferSize: 1, refCount: false }),
            );
            this._vitrine$ = carga$;
        }
        return this._vitrine$;
    }

    NotificarAlteracao(): void {
        this._alterado.next();
    }
}
