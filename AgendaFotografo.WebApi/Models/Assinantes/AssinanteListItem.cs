using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Models.Assinatura;

namespace AgendaFotografo.WebApi.Models.Assinantes;

/// <summary>Linha da lista de assinantes. Nomes C# exatos no JSON.</summary>
public class AssinanteListItem
{
    public Guid Id { get; set; }
    public string ASS_NOME { get; set; } = string.Empty;
    public string ASS_EMAIL { get; set; } = string.Empty;
    public string? ASS_TELEFONE { get; set; }
    public string? ASS_CPF_CNPJ { get; set; }
    public bool ASS_ATIVO { get; set; }

    /// <summary>"yyyy-MM-dd"; nulo = sem prazo.</summary>
    public DateOnly? ASS_TESTE_ATE { get; set; }
    public OrigemAssinante ASS_ORIGEM { get; set; }
    public TipoAssinante ASS_TIPO { get; set; }

    /// <summary>Plano da conta (planos 24 e 26); no Gratuito (ASS_TIPO = 2) é o <c>PlanosPadrao.GratuitoId</c>.</summary>
    public Guid? ASS_PLANO_ID { get; set; }

    /// <summary>Nome do plano (no Gratuito também, desde o plano 26).</summary>
    public string? PlanoNome { get; set; }

    /// <summary>Nulo = sem prazo; 0 = teste encerrado.</summary>
    public int? TesteDiasRestantes { get; set; }
    public bool ExigirTrocaSenha { get; set; }
    public DateTime? LastLogin { get; set; }

    /// <summary>Assinatura no Asaas (plano 34), da linha que vale: nulos se nunca assinou ou com o pagamento desligado.</summary>
    public StatusAssinatura? AssinaturaStatus { get; set; }
    public SituacaoPagamento? AssinaturaPagamento { get; set; }
    public DateOnly? AssinaturaPagoAte { get; set; }
    public DateOnly? AssinaturaPrimeiraCobranca { get; set; }

    /// <summary>Bloqueio por pagamento (plano 37), somente saída; nulo = a conta não seria bloqueada.</summary>
    public AcessoPagamento? AcessoPagamento { get; set; }

    /// <summary>Motivo do bloqueio (plano 37), somente saída; só vem junto com <c>AcessoPagamento</c>.</summary>
    public MotivoBloqueio? AcessoMotivo { get; set; }

    /// <summary>Pendência no Asaas (plano 37), somente saída.</summary>
    public PendenciaAssinatura? AssinaturaPendencia { get; set; }
}
