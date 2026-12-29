using System.Text.Json.Serialization;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Models.Assinatura;

namespace AgendaFotografo.WebApi.Models.Assinantes;

/// <summary>
/// Ficha do assinante (entrada e saída). Nomes C# exatos no JSON. Na entrada só são lidos Id, ASS_NOME, ASS_CPF_CNPJ,
/// ASS_EMAIL, ASS_TELEFONE e ASS_TESTE_ATE (e ASS_PLANO_ID só no Criar e DocumentoAoAbrir só no Atualizar); os demais campos são somente de saída.
/// </summary>
public class AssinanteModel
{
    public Guid? Id { get; set; }
    public string ASS_NOME { get; set; } = string.Empty;

    /// <summary>Opcional. Trafega só com dígitos.</summary>
    public string? ASS_CPF_CNPJ { get; set; }

    /// <summary>
    /// Somente entrada, só no Atualizar (plano 32): o CPF/CNPJ que a ficha recebeu ao abrir (nulo ou vazio = sem documento). Nunca é
    /// devolvido nem registrado em log.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DocumentoAoAbrir { get; set; }
    public string ASS_EMAIL { get; set; } = string.Empty;

    /// <summary>Opcional. Trafega só com dígitos.</summary>
    public string? ASS_TELEFONE { get; set; }

    /// <summary>Entrada e saída. Último dia do teste grátis ("yyyy-MM-dd"); nulo = sem prazo. Data passada é permitida.</summary>
    public DateOnly? ASS_TESTE_ATE { get; set; }

    // Somente saída
    public bool ASS_ATIVO { get; set; }
    public OrigemAssinante ASS_ORIGEM { get; set; }

    /// <summary>Somente saída (1 = com plano, 2 = Gratuito); o body é sempre ignorado.</summary>
    public TipoAssinante ASS_TIPO { get; set; }

    /// <summary>
    /// Plano da conta (planos 24 e 26; no Gratuito é o <c>PlanosPadrao.GratuitoId</c>). Entrada só no Criar (nulo = plano do autocadastro;
    /// o Gratuito é recusado); o Atualizar ignora (a troca é pelo AlterarPlano).
    /// </summary>
    public Guid? ASS_PLANO_ID { get; set; }

    /// <summary>Somente saída: nome do plano (no Gratuito também, desde o plano 26).</summary>
    public string? PlanoNome { get; set; }

    /// <summary>Nulo = sem prazo; 0 = teste encerrado.</summary>
    public int? TesteDiasRestantes { get; set; }
    public bool ExigirTrocaSenha { get; set; }
    public DateTime? LastLogin { get; set; }
    public DateTime? CreatedAt { get; set; }

    /// <summary>Somente saída, só no Atualizar (plano 32): texto quando a ficha foi salva mas o Asaas não foi atualizado.</summary>
    public string? AvisoAsaas { get; set; }

    /// <summary>Assinatura no Asaas (plano 34), da linha que vale, somente saída: nulos se nunca assinou ou com o pagamento desligado.</summary>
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

    /// <summary>Última conferência no Asaas que terminou com sucesso (plano 37), somente saída e só na ficha.</summary>
    public DateTime? AssinaturaConferidaEm { get; set; }
}
