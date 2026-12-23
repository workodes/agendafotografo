import { Routes } from '@angular/router';
import { atividadeDetailsResolver, atividadeListResolver } from 'app/resolvers/atividade.resolver';
import { UsoDetailsComponent } from './uso-details/uso-details.component';
import { UsoIndexComponent } from './uso-index/uso-index.component';

// Uso das contas (Admin, plano 29): lista com a ficha da conta no MatDrawer (`:id`). Só leitura: não há `novo`.
export default [
    {
        path: '',
        component: UsoIndexComponent,
        resolve: { data: atividadeListResolver },
        children: [
            { path: ':id', component: UsoDetailsComponent, resolve: { data: atividadeDetailsResolver } },
        ],
    },
] as Routes;
