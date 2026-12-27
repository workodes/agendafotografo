namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Situação do pagamento de uma assinatura Ativa ou Atrasada (plano 34). Valores fixos (número no JSON).</summary>
public enum SituacaoPagamento
{
    Agendado = 1,
    Confirmado = 2,
    EmConfirmacao = 3,
    EmAtraso = 4
}
