namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>
/// Linha da lista "Uso das contas" (plano 29). Nunca traz documento (CPF/CNPJ), telefone, <c>LastLogin</c> nem ids de terceiros.
/// <see cref="Situacao"/> é nula no Gratuito (a tela mostra o texto neutro de candidaturas).
/// </summary>
public class AtividadeListItem
{
    public Guid Id { get; set; }
    public string ASS_NOME { get; set; } = string.Empty;
    public string ASS_EMAIL { get; set; } = string.Empty;
    public bool ASS_ATIVO { get; set; }
    public TipoContaUso TipoConta { get; set; }
    public string? PlanoNome { get; set; }
    public DateTime? CadastradoEm { get; set; }
    public DateTime? UltimaAcaoEm { get; set; }
    public TipoAtividade? UltimaAcaoTipo { get; set; }

    /// <summary>Quantidade de ações nos últimos 30 dias (dia de hoje incluído).</summary>
    public int Acoes30Dias { get; set; }

    /// <summary>Dias distintos com ação nos últimos 30 dias (dia de hoje incluído).</summary>
    public int DiasComAcao30 { get; set; }

    public SituacaoUso? Situacao { get; set; }
}
