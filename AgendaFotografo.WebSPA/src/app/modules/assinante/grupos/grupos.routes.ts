import { Routes } from '@angular/router';
import { grupoDetailsResolver, grupoListResolver } from 'app/resolvers/grupo.resolver';
import { GrupoDetailsComponent } from './grupo-details/grupo-details.component';
import { GrupoIndexComponent } from './grupo-index/grupo-index.component';

export default [
    {
        path: '',
        component: GrupoIndexComponent,
        resolve: { data: grupoListResolver },
        children: [
            { path: 'novo', component: GrupoDetailsComponent, resolve: { data: grupoDetailsResolver } },
            { path: ':id', component: GrupoDetailsComponent, resolve: { data: grupoDetailsResolver } },
        ],
    },
] as Routes;
