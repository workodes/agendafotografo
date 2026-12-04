/* eslint-disable @typescript-eslint/naming-convention */
// Resposta de POST UpgradePlano/Trocar (plano 27). Depois dela a sessão cai: a pessoa entra de novo.
export class TrocarPlanoResponse {
    PlanoNome: string;
    /** Dias do teste grátis quando o plano tem teste; senão null. */
    DiasGratis: number | null;
}
