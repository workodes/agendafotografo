import { Routes } from '@angular/router';
import { AssinaturaIndexComponent } from './assinatura-index/assinatura-index.component';

// Minha assinatura (planos 32 e 33): sem resolver (a tela tem carregando e "Tentar de novo").
export default [
    { path: '', component: AssinaturaIndexComponent },
] as Routes;
