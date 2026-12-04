import { Routes } from '@angular/router';
import { VagaDetalheComponent } from './vaga-detalhe/vaga-detalhe.component';
import { VagaListaComponent } from './vaga-lista/vaga-lista.component';

// Plano 25: aba Vagas, igual para o Fotografo e para o Assinante (o prefixo vem do perfil da sessão).
export default [
    { path: '', pathMatch: 'full', component: VagaListaComponent },
    { path: ':id', component: VagaDetalheComponent },
] as Routes;
