/* eslint-disable @typescript-eslint/naming-convention */
// CadastroGoogleModel da API (POST Auth/CadastrarGoogle). O e-mail vem do token, nunca do body.
export class CadastroGoogleModel {
    IdToken: string;
    ASS_NOME: string;
    ASS_TELEFONE: string;
    ASS_CPF_CNPJ: string;
    /** Plano escolhido na vitrine (plano 26); null = plano do autocadastro. O tipo da conta vem do plano (ASS_TIPO saiu do contrato). */
    PlanoId: string | null;
    /** Plano 28: true só no link de convite do fotógrafo (/sign-up/fotografo); a API ignora PlanoId e cria a conta no Gratuito. Nos demais cadastros não é enviado. */
    ConviteFotografo?: boolean;
}
