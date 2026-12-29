namespace AgendaFotografo.Domain.Enums;

/// <summary>
/// Pendência no Asaas que o sistema não resolve sozinho (plano 37). Valores fixos (número no JSON, int no banco; manter sincronia com o
/// front).
/// </summary>
public enum PendenciaAssinatura
{
    /// <summary>Mais de uma assinatura ativa na conta.</summary>
    DuasAssinaturas = 1,

    /// <summary>A assinatura gravada não foi encontrada no Asaas.</summary>
    NaoEncontrada = 2,

    /// <summary>Assinatura inativa no Asaas (sem ter sido removida).</summary>
    Inativa = 3,

    /// <summary>A assinatura já teve mês pago e o Asaas não devolve nenhuma cobrança.</summary>
    SemCobrancas = 4,

    /// <summary>Assinatura que o banco não conhece ou em situação não prevista.</summary>
    Desconhecida = 5
}
