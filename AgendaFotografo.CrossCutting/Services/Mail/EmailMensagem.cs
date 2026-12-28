namespace AgendaFotografo.CrossCutting.Services.Mail;

/// <summary>
/// E-mail na fila de envio em segundo plano. <c>Tipo</c> e <c>UsuarioId</c> servem só para o log (nunca o conteúdo). <c>AoFalhar</c>
/// (opcional) é chamado só quando o envio falhou e o e-mail com certeza não foi entregue (ver <see cref="EmailService.EntregaIncerta"/>).
/// Não é chamado no encerramento da API.
/// </summary>
public record EmailMensagem(string Para, string? NomePara, string Assunto, string Html, string? Texto, string Tipo, string? UsuarioId,
    Func<Task>? AoFalhar = null);
