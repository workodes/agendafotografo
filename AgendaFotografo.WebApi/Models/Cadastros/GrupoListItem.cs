namespace AgendaFotografo.WebApi.Models.Cadastros;

/// <summary>Linha da lista de grupos. QtdMembros conta todos os membros do grupo.</summary>
public class GrupoListItem
{
    public Guid Id { get; set; }
    public string GRU_NOME { get; set; } = string.Empty;
    public bool GRU_ATIVO { get; set; }
    public int QtdMembros { get; set; }
}
