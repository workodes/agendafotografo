namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>Ficha de uma conta (plano 29): cabeçalho da lista mais a linha do tempo das ações (até <c>AtividadeConsultas.LimiteLinhaDoTempo</c> itens, da mais recente).</summary>
public class AtividadeContaModel : AtividadeListItem
{
    public List<AtividadeLinhaItem> Linha { get; set; } = [];
}

/// <summary>Uma ação na linha do tempo. <see cref="EventoNome"/> só em ações ligadas a evento (nada de nomes de membros, organizadores ou pendências).</summary>
public class AtividadeLinhaItem
{
    public TipoAtividade Tipo { get; set; }
    public DateTime Quando { get; set; }
    public string? EventoNome { get; set; }
}
