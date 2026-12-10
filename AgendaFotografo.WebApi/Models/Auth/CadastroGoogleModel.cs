namespace AgendaFotografo.WebApi.Models.Auth;

/// <summary>Completar o cadastro depois do Google. Sem e-mail: ele vem sempre do token.</summary>
public class CadastroGoogleModel
{
    public string IdToken { get; set; } = string.Empty;
    public string ASS_NOME { get; set; } = string.Empty;
    public string ASS_TELEFONE { get; set; } = string.Empty;
    public string ASS_CPF_CNPJ { get; set; } = string.Empty;

    /// <summary>
    /// Plano escolhido na vitrine (plano 26). Nulo ou vazio = plano do autocadastro ("Organizador completo"). Tem de existir, estar ativo e na
    /// vitrine (conferido no banco); senão, 400 "Este plano não está disponível. Escolha outro plano.". O plano Gratuito cria a conta de
    /// fotógrafo grátis (role Fotografo); qualquer outro, a conta com plano. Plano 26: o antigo <c>ASS_TIPO</c> saiu (se vier no JSON, é ignorado).
    /// </summary>
    public Guid? PlanoId { get; set; }

    /// <summary>
    /// Plano 28 (convite do fotógrafo por link único). Com <c>true</c>, a API ignora o <c>PlanoId</c> e cadastra a conta no plano Gratuito
    /// (<c>PlanosPadrao.GratuitoId</c>), conferido no banco e ativo, mesmo que ele esteja fora da vitrine. Padrão <c>false</c> (JSON sem o campo
    /// se comporta como antes).
    /// </summary>
    public bool ConviteFotografo { get; set; }
}
