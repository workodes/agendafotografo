using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Models.Assinatura;

namespace AgendaFotografo.WebApi.Services.Asaas;

/// <summary>O que as telas mostram da assinatura (plano 34). Ponto único para "Minha assinatura" e para o Admin.</summary>
public static class AssinaturaExibicao
{
    /// <summary>Linha a mostrar: a vigente, senão a Aguardando, senão a mais nova.</summary>
    /// <param name="linhas">Linhas de uma conta, no ambiente em uso, da mais nova para a mais antiga.</param>
    public static Assinatura? LinhaAtual(IReadOnlyCollection<Assinatura> linhas)
        => linhas.FirstOrDefault(l => Assinatura.EhVigente(l.ASN_STATUS))
            ?? linhas.FirstOrDefault(l => l.ASN_STATUS == StatusAssinatura.Aguardando)
            ?? linhas.FirstOrDefault();

    /// <summary>Nulo sem assinatura Ativa ou Atrasada.</summary>
    public static SituacaoPagamento? Pagamento(Assinatura? linha, DateOnly hoje)
        => linha is null || !Assinatura.EhVigente(linha.ASN_STATUS) ? null
            : linha.ASN_STATUS == StatusAssinatura.Atrasada ? SituacaoPagamento.EmAtraso
            : linha.ASN_PAGO_ATE >= hoje ? SituacaoPagamento.Confirmado
            : linha.ASN_PAGO_ATE is null && linha.ASN_PRIMEIRA_COBRANCA > hoje ? SituacaoPagamento.Agendado
            : SituacaoPagamento.EmConfirmacao;
}
