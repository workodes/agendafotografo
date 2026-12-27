using AgendaFotografo.CrossCutting.Services.Asaas.Models;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>Como terminou a conferência de uma conta no Asaas (plano 34). Uso interno; não trafega no JSON.</summary>
public enum ResultadoConferencia
{
    Atualizada,

    /// <summary>A trava da conta estava em uso.</summary>
    Ocupada,

    /// <summary>O Asaas não respondeu como esperado (ou outro erro passageiro).</summary>
    Falha,

    /// <summary>429, 401 ou 403: não adianta consultar outras contas agora.</summary>
    LimiteOuChaveRecusada,

    /// <summary>Situação que o sistema não resolve sozinho (ex.: duas assinaturas).</summary>
    Pendencia
}

/// <summary>
/// <paramref name="PagoAte"/> e <paramref name="Atrasada"/> só valem quando <paramref name="Resultado"/> é
/// <see cref="ResultadoConferencia.Atualizada"/>; nos demais casos nada pode ser gravado. <paramref name="PrimeiroDesfeito"/> (plano 35):
/// há cobrança estornada ou contestada e nenhuma paga.
/// </summary>
public record PagamentoCalculado(ResultadoConferencia Resultado, DateOnly? PagoAte = null, bool Atrasada = false,
    bool PrimeiroDesfeito = false);

/// <summary>Cálculo do pagamento a partir das cobranças de uma assinatura (plano 34). Funções puras.</summary>
public static class AsaasPagamentoCalculo
{
    private enum Situacao { Paga, Vencida, Desfeita, EmAberto }

    /// <summary>
    /// "Pago até" = maior vencimento entre as pagas + 1 mês. Atrasada = a cobrança mais recente já resolvida (paga, vencida ou desfeita) não
    /// está paga; no empate vale a paga. Cobrança removida: a paga continua contando (o dinheiro entrou) e a desfeita também; a vencida ou em
    /// aberto é ignorada, porque não é mais devida. Status desconhecido = falha; lista vazia em quem já tem "pago até" = pendência.
    /// Plano 35: o "pago até" já gravado só diminui com estorno ou contestação de vencimento posterior ao da última paga; uma lista só com
    /// cobranças em aberto ou vencidas mantém a data.
    /// </summary>
    /// <param name="cobrancas">Todas as cobranças da assinatura.</param>
    /// <param name="diaContratado">Dia do mês da primeira cobrança.</param>
    /// <param name="pagoAteAtual">"Pago até" já gravado.</param>
    public static PagamentoCalculado Calcular(IReadOnlyCollection<AsaasCobranca> cobrancas, int diaContratado, DateOnly? pagoAteAtual)
    {
        if (cobrancas.Count == 0)
            return pagoAteAtual is null
                ? new PagamentoCalculado(ResultadoConferencia.Atualizada)
                : new PagamentoCalculado(ResultadoConferencia.Pendencia);

        DateOnly? paga = null, naoPaga = null, desfeita = null;
        foreach (var cobranca in cobrancas)
        {
            Situacao? situacao = cobranca.Status switch
            {
                // Estorno pedido e ainda não concluído não desfaz o mês
                "CONFIRMED" or "RECEIVED" or "RECEIVED_IN_CASH" or "DUNNING_RECEIVED" or "REFUND_REQUESTED" or "REFUND_IN_PROGRESS"
                    => Situacao.Paga,
                "OVERDUE" or "DUNNING_REQUESTED" => Situacao.Vencida,
                "REFUNDED" or "CHARGEBACK_REQUESTED" or "CHARGEBACK_DISPUTE" or "AWAITING_CHARGEBACK_REVERSAL" => Situacao.Desfeita,
                "PENDING" or "AWAITING_RISK_ANALYSIS" => Situacao.EmAberto,
                _ => null
            };

            if (cobranca.Deleted && situacao is not (Situacao.Paga or Situacao.Desfeita)) continue;
            if (situacao is null || cobranca.DueDate is not { } vencimento) return new PagamentoCalculado(ResultadoConferencia.Falha);

            if (situacao == Situacao.Paga)
            {
                if (paga is null || vencimento > paga) paga = vencimento;
            }
            else if (situacao != Situacao.EmAberto)
            {
                if (naoPaga is null || vencimento > naoPaga) naoPaga = vencimento;
                if (situacao == Situacao.Desfeita && (desfeita is null || vencimento > desfeita)) desfeita = vencimento;
            }
        }

        DateOnly? pagoAte = paga is { } ultima ? PagoAte(ultima, diaContratado) : null;

        // Só a prova de um estorno faz a data gravada recuar
        var comprovado = desfeita is not null && (paga is null || desfeita > paga);
        if (!comprovado && pagoAteAtual is not null && (pagoAte is null || pagoAte < pagoAteAtual)) pagoAte = pagoAteAtual;

        return new PagamentoCalculado(ResultadoConferencia.Atualizada, pagoAte,
            naoPaga is not null && (paga is null || naoPaga > paga),
            paga is null && desfeita is not null);
    }

    /// <summary>
    /// Vencimento + 1 mês. Se o vencimento caiu no último dia do mês por falta do dia contratado (ex.: contrato no dia 31, cobrança em 28/02),
    /// a soma volta ao dia contratado (31/03).
    /// </summary>
    public static DateOnly PagoAte(DateOnly vencimento, int diaContratado)
    {
        var proximo = vencimento.AddMonths(1);
        var encurtado = vencimento.Day < diaContratado && vencimento.Day == DateTime.DaysInMonth(vencimento.Year, vencimento.Month);
        return encurtado
            ? new DateOnly(proximo.Year, proximo.Month, Math.Min(diaContratado, DateTime.DaysInMonth(proximo.Year, proximo.Month)))
            : proximo;
    }
}
