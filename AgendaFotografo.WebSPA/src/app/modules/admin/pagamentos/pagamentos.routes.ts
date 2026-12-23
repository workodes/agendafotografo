import { Routes } from '@angular/router';
import { PagamentosIndexComponent } from './pagamentos-index/pagamentos-index.component';

// Pagamentos (Admin, plano 31): situação da conexão com o Asaas. Sem resolver: a consulta pode levar 10 s.
export default [
    { path: '', component: PagamentosIndexComponent },
] as Routes;
