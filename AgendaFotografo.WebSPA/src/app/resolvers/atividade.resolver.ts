import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, ResolveFn } from '@angular/router';
import { catchError, forkJoin } from 'rxjs';
import { AtividadeService } from 'app/services/atividade.service';
import { AuthorizationErrorHandlerService } from 'app/services/utils/authorization-error-handler.service';

// Carga inicial da tela "Uso das contas": resumo (cartões e gráfico) e a lista (página 1, só ativos).
export const atividadeListResolver: ResolveFn<any> = () => {
    const service = inject(AtividadeService);
    const errorHandler = inject(AuthorizationErrorHandlerService);

    return forkJoin({
        resumo: service.Resumo(),
        lista: service.GetAllPaginated({ page: 1, pageSize: 25, ativo: 'true' }),
    }).pipe(catchError(error => errorHandler.handle(error)));
};

// Ficha da conta com a linha do tempo.
export const atividadeDetailsResolver: ResolveFn<any> = (route: ActivatedRouteSnapshot) => {
    const service = inject(AtividadeService);
    const errorHandler = inject(AuthorizationErrorHandlerService);

    return forkJoin({
        conta: service.Get(route.paramMap.get('id')!),
    }).pipe(catchError(error => errorHandler.handle(error)));
};
