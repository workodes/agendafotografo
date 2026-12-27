/* eslint-disable @typescript-eslint/naming-convention */
import { AcessoAviso } from 'app/models/enums/AcessoAviso';
// GET Auth/Modulos (plano 24; só Assinante, no-store): plano e módulos liberados (números do enum ModuloPlano).
export class ModulosUsuario {
    /** Nome do plano; null = conta sem plano (só a base). */
    PlanoNome: string | null;
    Modulos: number[];
    /** Plano 30: TipoPlano (1 Individual, 2 Organizador); null = Admin/Fotografo (não chamam este endpoint). */
    PlanoTipo?: number | null;
    /** Plano 33: o pagamento está configurado no servidor. */
    PagamentoDisponivel?: boolean;
    /** Plano 35: conta sem teste e sem pagamento. */
    AcessoBloqueado?: boolean;
    /** Plano 35: aviso antes do bloqueio (AcessoAviso). */
    AcessoAviso?: AcessoAviso | null;
    /** Plano 35: último dia liberado, "AAAA-MM-DD". */
    AcessoAte?: string | null;
}
