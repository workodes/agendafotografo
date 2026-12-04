namespace AgendaFotografo.WebApi.Models.Assinantes;

/// <summary>
/// Entrada do <c>Assinante/AlterarPlano</c> (planos 24 e 26). <c>ASS_PLANO_ID</c> é obrigatório; o plano Gratuito
/// (<c>PlanosPadrao.GratuitoId</c>) deixa a conta como Gratuito (só vê a agenda da escala). O antigo campo <c>Gratuito</c> saiu (plano 26):
/// se vier, é ignorado.
/// </summary>
public class AssinantePlanoModel
{
    public Guid Id { get; set; }
    public Guid? ASS_PLANO_ID { get; set; }
}
