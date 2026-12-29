using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.Domain.Entities;

/// <summary>
/// Assinatura de um plano pago no Asaas (plano 33): o que foi contratado e o Checkout que leva até ela. Gravada só pelo servidor.
/// Os códigos do Asaas e o link não saem em nenhum campo com nome próprio e nunca vão a logs.
/// </summary>
public class Assinatura : BaseEntity
{
    /// <summary>
    /// Assinatura vigente: existe no Asaas, em dia ou em atraso (plano 34). Definição única; enquanto houver uma, a conta não recebe outro
    /// link de pagamento. Em consulta do EF, usar <c>StatusVigentes.Contains(...)</c> (o tipo de interface evita o <c>Contains</c> de span,
    /// que o EF 9 não traduz).
    /// </summary>
    public static readonly IReadOnlyList<StatusAssinatura> StatusVigentes = [StatusAssinatura.Ativa, StatusAssinatura.Atrasada];

    public static bool EhVigente(StatusAssinatura status) => StatusVigentes.Contains(status);

    public Guid ASN_ASSINANTE_ID { get; set; }
    public Assinante? Assinante { get; set; }

    /// <summary>Plano contratado (pode diferir do plano atual da conta se o Admin trocar depois).</summary>
    public Guid ASN_PLANO_ID { get; set; }
    public Plano? Plano { get; set; }

    /// <summary>Valor contratado. Mudar o preço do plano não altera este campo.</summary>
    public decimal ASN_VALOR { get; set; }

    /// <summary>Data da primeira cobrança enviada ao Asaas.</summary>
    public DateOnly ASN_PRIMEIRA_COBRANCA { get; set; }

    public StatusAssinatura ASN_STATUS { get; set; } = StatusAssinatura.Aguardando;

    /// <summary>Ambiente do Asaas (1 Sandbox, 2 Produção; enum <c>AmbienteAsaas</c> do CrossCutting, que o Domain não referencia).</summary>
    public int ASN_AMBIENTE { get; set; }

    /// <summary>Código do cliente no Asaas (<c>cus_...</c>) usado nesta assinatura.</summary>
    public string ASN_CLIENTE { get; set; } = string.Empty;

    /// <summary>Código do Checkout no Asaas.</summary>
    public string ASN_CHECKOUT { get; set; } = string.Empty;

    /// <summary>Link de pagamento. Apagado quando o Checkout deixa de valer.</summary>
    public string? ASN_CHECKOUT_LINK { get; set; }

    /// <summary>Até quando o Checkout pode ser pago.</summary>
    public DateTime ASN_CHECKOUT_VALIDADE { get; set; }

    /// <summary>Código da assinatura no Asaas (<c>sub_...</c>). Nulo enquanto ela não foi vista.</summary>
    public string? ASN_CODIGO { get; set; }

    /// <summary>Último dia coberto por cobrança paga (plano 34). Nulo = nenhuma paga vista. Nunca é derrubado por falha de consulta.</summary>
    public DateOnly? ASN_PAGO_ATE { get; set; }

    /// <summary>Há cobrança estornada ou contestada e nenhuma paga (plano 35): distingue "nunca paga" de "primeiro pagamento desfeito".</summary>
    public bool ASN_ESTORNADA { get; set; }

    /// <summary>Última conferência no Asaas que terminou com sucesso, cobranças inclusive (plano 35). É a prova exigida para bloquear.</summary>
    public DateTime? ASN_CONFERIDA_EM { get; set; }

    /// <summary>Quando a conferência diária deve olhar esta conta de novo (plano 34).</summary>
    public DateTime? ASN_PROXIMA_CONFERENCIA { get; set; }

    /// <summary>
    /// Pendência vista na última consulta ao Asaas (plano 37), igual em todas as linhas da conta no ambiente. Conferência com sucesso limpa;
    /// falha de rede não altera.
    /// </summary>
    public PendenciaAssinatura? ASN_PENDENCIA { get; set; }
}
