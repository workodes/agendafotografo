import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { copiarTexto } from 'app/utils/copiar-texto';
import { textoConviteFotografo, urlConviteFotografo } from 'app/utils/convite-fotografo';
import { urlWhatsApp } from 'app/utils/link-publico';

/**
 * Modal "Convidar fotógrafo" (plano 28): mostra o link único de cadastro do fotógrafo, a prévia da mensagem e duas ações
 * ("Enviar pelo WhatsApp" e "Copiar link"). Sem HTTP. "Copiar link" chama `copiarTexto` direto no clique (Safari do iPhone).
 */
@Component({
    standalone: true,
    selector: 'convidar-fotografo-dialog',
    templateUrl: './convidar-fotografo-dialog.component.html',
    imports: [CommonModule, MatButtonModule, MatDialogModule, MatIconModule],
})
export class ConvidarFotografoDialogComponent {
    readonly url = urlConviteFotografo();
    readonly texto = textoConviteFotografo(this.url);
    readonly linkWhatsApp = urlWhatsApp(this.texto);

    // Resultado da cópia, lido pelo leitor de tela (`role="status"`); vazio até a primeira tentativa.
    mensagemCopia = '';
    copiou = false;

    copiar(): void {
        copiarTexto(this.url).then(ok => {
            this.copiou = ok;
            this.mensagemCopia = ok
                ? 'Link copiado.'
                : 'Não foi possível copiar. Selecione o endereço acima e copie manualmente.';
        });
    }

    selecionar(campo: HTMLInputElement): void {
        campo.select();
    }
}
