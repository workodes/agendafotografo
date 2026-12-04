import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, ResolveFn } from '@angular/router';
import { catchError, forkJoin } from 'rxjs';
import { MembroService } from 'app/services/membro.service';
import { GrupoService } from 'app/services/grupo.service';
import { AuthorizationErrorHandlerService } from 'app/services/utils/authorization-error-handler.service';

// Carga inicial da listagem (página 1, só ativos).
export const grupoListResolver: ResolveFn<any> = () => {
    const service = inject(GrupoService);
    const errorHandler = inject(AuthorizationErrorHandlerService);

    return forkJoin({
        lista: service.GetAllPaginated(1, 25, '', 'true'),
    }).pipe(catchError(error => errorHandler.handle(error)));
};

// Ficha: grupo (edição) e membros ativos para escolher. Em "novo" só as opções.
export const grupoDetailsResolver: ResolveFn<any> = (route: ActivatedRouteSnapshot) => {
    const service = inject(GrupoService);
    const membros = inject(MembroService);
    const errorHandler = inject(AuthorizationErrorHandlerService);
    const id = route.paramMap.get('id');

    return forkJoin({
        ...(id ? { grupo: service.Get(id) } : {}),
        membros: membros.Opcoes(true),
    }).pipe(catchError(error => errorHandler.handle(error)));
};
