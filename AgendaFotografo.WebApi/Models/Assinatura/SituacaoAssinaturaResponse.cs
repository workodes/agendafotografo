using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Resposta de <c>GET Assinatura/Situacao</c> e <c>POST Assinatura/Conferir</c> (planos 32 e 33). Nomes C# exatos no JSON.</summary>
public class SituacaoAssinaturaResponse
{
    public bool Disponivel { get; set; }

    /// <summary>Motivo, quando não disponível.</summary>
    public string? Mensagem { get; set; }

    /// <summary>Do plano atual; com assinatura Ativa, o contratado.</summary>
    public string? PlanoNome { get; set; }
    public decimal PlanoValor { get; set; }

    /// <summary>Conta sem CPF/CNPJ.</summary>
    public bool PrecisaDocumento { get; set; }

    /// <summary>Conta sem telefone utilizável (vazio, DDD inexistente ou número em formato errado). O número nunca sai na resposta.</summary>
    public bool PrecisaTelefone { get; set; }

    /// <summary>Falso só quando há um Checkout aberto que pode ser reaproveitado.</summary>
    public bool PrecisaEndereco { get; set; }

    /// <summary>Número do enum; nulo = nunca assinou.</summary>
    public StatusAssinatura? Status { get; set; }

    /// <summary>Calculada; com assinatura Ativa, a contratada. Sai como "AAAA-MM-DD".</summary>
    public DateOnly? PrimeiraCobranca { get; set; }

    /// <summary>A primeira cobrança é hoje, no horário do servidor (Brasília), que é o que vale; o relógio do aparelho pode estar em outro dia.</summary>
    public bool CobrancaHoje { get; set; }

    /// <summary>Número do enum (plano 34); nulo sem assinatura Ativa ou Atrasada.</summary>
    public SituacaoPagamento? Pagamento { get; set; }

    /// <summary>Último dia coberto por cobrança paga, o maior da conta (plano 36). Sai como "AAAA-MM-DD"; nulo = nenhuma paga vista.</summary>
    public DateOnly? PagoAte { get; set; }

    /// <summary>Bloqueada por falta de pagamento (plano 35).</summary>
    public bool AcessoBloqueado { get; set; }

    /// <summary>Já teve assinatura e não há vigente (plano 36).</summary>
    public bool Cancelada { get; set; }

    /// <summary>Maior data entre o teste e o "pago até", se for de hoje em diante. Sai como "AAAA-MM-DD".</summary>
    public DateOnly? UsaAte { get; set; }

    /// <summary>Só com a assinatura em dia. Sai como "AAAA-MM-DD".</summary>
    public DateOnly? ProximaCobranca { get; set; }

    /// <summary>Assinatura Ativa com a próxima cobrança a pelo menos 2 dias.</summary>
    public bool PodeTrocarCartao { get; set; }

    /// <summary>Assinatura Atrasada, sem o primeiro pagamento desfeito.</summary>
    public bool PodePagarFatura { get; set; }

    /// <summary>Há um Checkout de troca de cartão que ainda pode ser pago.</summary>
    public bool TrocaEmAndamento { get; set; }

    // "Voltar a assinar": só com a assinatura Atrasada e o plano atual assinável; fora disso, nulos e falso

    /// <summary>Nome do plano atual da conta.</summary>
    public string? PlanoAtualNome { get; set; }

    /// <summary>Preço atual do plano (o <see cref="PlanoValor"/> é o contratado).</summary>
    public decimal? PrecoAtual { get; set; }

    /// <summary>Data da primeira cobrança se voltar a assinar agora. Sai como "AAAA-MM-DD".</summary>
    public DateOnly? PrimeiraCobrancaAoVoltar { get; set; }

    /// <summary>Essa data é hoje, no horário do servidor.</summary>
    public bool CobrancaHojeAoVoltar { get; set; }
}
