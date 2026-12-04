namespace AgendaFotografo.Domain.Enums;

/// <summary>
/// Tipo do plano (plano 27): classifica o plano para a oferta de upgrade da conta Gratuito. Valores fixos (número no JSON, int no banco).
/// O 0 não é membro do enum: é só o valor de transição da migration <c>PlanoTipo</c> (linhas antigas), tratado pelo Seed.
/// </summary>
public enum TipoPlano
{
    Individual = 1,
    Organizador = 2
}
