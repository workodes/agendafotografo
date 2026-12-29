import { Component } from '@angular/core';
import { SUPORTE_TELEFONE, SUPORTE_WHATSAPP } from 'app/core/constants/Contato';

/** Link do WhatsApp do suporte, para usar no meio de uma frase (herda a cor e o tamanho do texto). */
@Component({
    selector: 'app-link-suporte',
    standalone: true,
    templateUrl: './link-suporte.component.html',
})
export class LinkSuporteComponent {
    readonly telefone = SUPORTE_TELEFONE;
    readonly link = SUPORTE_WHATSAPP;
}
