/* eslint-disable @typescript-eslint/naming-convention */
import { AtividadeListItem } from './AtividadeListItem';

// Um item da linha do tempo da ficha. Tipo = TipoAtividade; EventoNome só nas ações ligadas a evento.
export class AtividadeLinhaItem {
    Tipo: number;
    Quando: string;
    EventoNome?: string | null;
}

// api/Atividade/Obter (plano 29): os campos da lista mais a linha do tempo (até 50, da mais recente para a mais antiga).
export class AtividadeConta extends AtividadeListItem {
    Linha: AtividadeLinhaItem[];
}
