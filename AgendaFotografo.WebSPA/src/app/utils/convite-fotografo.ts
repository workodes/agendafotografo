// Convite do fotógrafo (plano 28): um link único para toda a equipe, sem HTTP, token ou dado de pessoa.
// O vínculo com a escala continua sendo só pelo CPF ou CNPJ gravado na Equipe.

/** URL do cadastro por convite: base do documento + "sign-up/fotografo" (a rota é pública e permanente: links já enviados). */
export function urlConviteFotografo(): string {
    return `${document.baseURI}sign-up/fotografo`;
}

/** Mensagem pronta para o WhatsApp, com o link SOZINHO numa linha (o app só reconhece o link assim). */
export function textoConviteFotografo(url: string): string {
    return `Oi! Cadastre-se grátis no quemclica para ver a sua escala nos meus eventos:\n\n${url}\n\nUse o mesmo CPF ou CNPJ que eu cadastrei para você na Equipe.`;
}
