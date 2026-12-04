import { inject } from '@angular/core';
import { AuthService } from 'app/core/auth/auth.service';
import { ROLE_NAMES } from 'app/core/constants/RoleNames';
import { NavigationService } from 'app/core/navigation/navigation.service';
import { PlanoModuloService } from 'app/core/services/plano-modulo.service';
import { UpgradePlanoService } from 'app/core/services/upgrade-plano.service';
import { switchMap } from 'rxjs';

// Dados necessários antes de renderizar qualquer rota protegida: o menu da role logada.
// Plano 24: para o Assinante, os módulos do plano são carregados antes (uma vez por página), porque o menu esconde os não liberados.
// Plano 27: para o Fotografo (Gratuito), os módulos com cadeado são carregados antes, porque o menu ganha um item por módulo.
export const initialDataResolver = () => {
    const navigation = inject(NavigationService);
    const role = inject(AuthService).getUserRole();
    if (role === ROLE_NAMES.Assinante)
        return inject(PlanoModuloService).GarantirCarregado().pipe(switchMap(() => navigation.get()));
    if (role === ROLE_NAMES.Fotografo)
        return inject(UpgradePlanoService).GarantirCarregado().pipe(switchMap(() => navigation.get()));
    return navigation.get();
};
