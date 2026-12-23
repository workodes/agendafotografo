import { inject } from '@angular/core';
import { ResolveFn } from '@angular/router';
import { catchError, forkJoin, of, switchMap } from 'rxjs';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { MembroService } from 'app/services/membro.service';
import { AuthorizationErrorHandlerService } from 'app/services/utils/authorization-error-handler.service';

// Opções do filtro de responsável da tela Pendências. Inclui os membros inativos (somenteAtivos = false) para filtrar o histórico.
// As pendências NÃO vêm daqui: o componente as carrega quando os filtros ou a página mudam.
export const pendenciaOpcoesResolver: ResolveFn<any> = () => {
    const errorHandler = inject(AuthorizationErrorHandlerService);
    const planoModulo = inject(PlanoModuloService);
    const membroService = inject(MembroService);

    // Plano 30: o plano Individual não tem Membro/Opcoes (403) nem filtro de responsável.
    return planoModulo.GarantirCarregado().pipe(
        switchMap(() => forkJoin({
            membros: planoModulo.Individual() ? of([]) : membroService.Opcoes(false),
        })),
        catchError(error => errorHandler.handle(error)),
    );
};
