namespace AgendaFotografo.WebApi.Models.Assinatura;

/// <summary>Item de <c>GET Assinatura/Historico</c> (plano 36). Sem link nem código.</summary>
public class CobrancaHistoricoItem
{
    /// <summary>Sai como "AAAA-MM-DD".</summary>
    public DateOnly Vencimento { get; set; }
    public decimal Valor { get; set; }
    public SituacaoCobranca Situacao { get; set; }
}
