import { Routes } from '@angular/router';
import { AgendaFotografoComponent } from 'app/modules/fotografo/agenda/agenda-fotografo.component';
import { EscalaDetalheComponent } from 'app/modules/fotografo/escala-detalhe/escala-detalhe.component';

// Eventos de outras equipes do coordenador (planos 23 e 35): lista e detalhe somente leitura, só com `EscalaCoordenador/*`.
export default [
    { path: '', component: AgendaFotografoComponent },
    { path: ':id', component: EscalaDetalheComponent },
] as Routes;
