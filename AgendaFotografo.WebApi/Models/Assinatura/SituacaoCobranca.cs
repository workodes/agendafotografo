namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Situação de uma cobrança no histórico (plano 36). Valores fixos (número no JSON).</summary>
public enum SituacaoCobranca
{
    Paga = 1,
    AVencer = 2,
    Vencida = 3,
    Estornada = 4,
    Contestada = 5,
    EmAnalise = 6
}
