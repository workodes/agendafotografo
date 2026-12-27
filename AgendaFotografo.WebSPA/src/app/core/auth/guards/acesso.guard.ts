import { inject } from '@angular/core';
import { ActivatedRouteSnapshot, CanActivateChildFn, Router } from '@angular/router';
import { AuthService } from 'app/core/auth/auth.service';
import { ROLE_NAMES } from 'app/core/constants/RoleNames';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { map, of } from 'rxjs';

// Plano 35: guarda de todo o bloco /assinante que NEGA por padrão. Conta bloqueada por falta de pagamento só abre rota marcada com
// `data.liberadoBloqueado` (nela ou num pai); as demais vão para Minha assinatura (Individual: Eventos de outras equipes).
// Rota nova nasce bloqueada. É conforto de tela: a API devolve 402 de qualquer forma.
export const AcessoGuard: CanActivateChildFn = route => {
    const authService = inject(AuthService);
    const planoModulo = inject(PlanoModuloService);
    const router = inject(Router);

    if (authService.getUserRole() !== ROLE_NAMES.Assinante)
        return of(true);

    return planoModulo.GarantirCarregado().pipe(
        map(() => {
            if (!planoModulo.acessoBloqueado())
                return true;
            for (let atual: ActivatedRouteSnapshot | null = route; atual; atual = atual.parent) {
                if (planoModulo.LiberaBloqueado(atual.routeConfig?.data?.['liberadoBloqueado']))
                    return true;
            }
            return router.parseUrl(planoModulo.RotaBloqueado());
        }),
    );
};
