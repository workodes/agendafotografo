import { inject } from '@angular/core';
import { ResolveFn } from '@angular/router';
import { catchError, forkJoin, of, switchMap } from 'rxjs';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { EventoService } from 'app/services/evento.service';
import { MembroService } from 'app/services/membro.service';
import { TipoEventoService } from 'app/services/tipo-evento.service';
import { AuthorizationErrorHandlerService } from 'app/services/utils/authorization-error-handler.service';

// Opções dos filtros da Agenda. Tipo e membro incluem os inativos (somenteAtivos = false) para filtrar também o histórico.
// Os eventos NÃO vêm daqui: o componente os carrega quando o mês ou os filtros mudam.
export const agendaOpcoesResolver: ResolveFn<any> = () => {
    const errorHandler = inject(AuthorizationErrorHandlerService);
    const planoModulo = inject(PlanoModuloService);
    const tipoService = inject(TipoEventoService);
    const membroService = inject(MembroService);
    const eventoService = inject(EventoService);

    // Plano 30: o plano Individual não tem Membro/Opcoes (403).
    return planoModulo.GarantirCarregado().pipe(
        switchMap(() => forkJoin({
            tipos: tipoService.Opcoes(false),
            membros: planoModulo.Individual() ? of([]) : membroService.Opcoes(false),
            cidades: eventoService.Cidades(),
        })),
        catchError(error => errorHandler.handle(error)),
    );
};
