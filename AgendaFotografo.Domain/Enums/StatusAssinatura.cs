namespace AgendaFotografo.Domain.Enums;

/// <summary>Situação de uma assinatura (plano 33). Valores fixos (número no JSON, int no banco).</summary>
public enum StatusAssinatura
{
    /// <summary>Há um Checkout criado e a assinatura ainda não foi vista no Asaas.</summary>
    Aguardando = 1,

    /// <summary>A assinatura existe no Asaas. Não quer dizer que foi paga.</summary>
    Ativa = 2,

    /// <summary>A assinatura existe no Asaas e a última cobrança resolvida venceu sem pagamento, foi estornada ou contestada (plano 34).</summary>
    Atrasada = 3,

    Cancelada = 4
}
