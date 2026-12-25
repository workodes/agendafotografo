import { Routes } from '@angular/router';
import { AssinaturaIndexComponent } from './assinatura-index/assinatura-index.component';

// Minha assinatura (plano 32): sem item de menu nesta etapa e sem resolver (a tela tem carregando e "Tentar de novo").
export default [
    { path: '', component: AssinaturaIndexComponent },
] as Routes;
