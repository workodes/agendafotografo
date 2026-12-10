/* eslint-disable @typescript-eslint/naming-convention */
// CadastroModel da API (POST Auth/Cadastrar). Telefone e CPF/CNPJ só com dígitos.
export class CadastroModel {
    ASS_NOME: string;
    ASS_EMAIL: string;
    ASS_TELEFONE: string;
    ASS_CPF_CNPJ: string;
    Senha: string;
    /** Plano escolhido na vitrine (plano 26); null = plano do autocadastro. O tipo da conta vem do plano (ASS_TIPO saiu do contrato). */
    PlanoId: string | null;
    /** Plano 28: true só no link de convite do fotógrafo (/sign-up/fotografo); a API ignora PlanoId e cria a conta no Gratuito. Nos demais cadastros não é enviado. */
    ConviteFotografo?: boolean;
}
