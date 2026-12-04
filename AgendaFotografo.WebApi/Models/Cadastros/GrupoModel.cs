using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Cadastros;

/// <summary>
/// Ficha do grupo (entrada e saída). Na entrada só são lidos Id, GRU_NOME e MembroIds; GRU_ATIVO e Membros são somente de saída.
/// Nunca traz documento do membro.
/// </summary>
public class GrupoModel
{
    public Guid? Id { get; set; }
    public string GRU_NOME { get; set; } = string.Empty;
    public List<Guid> MembroIds { get; set; } = [];

    // Somente saída
    public bool GRU_ATIVO { get; set; }
    public List<GrupoMembroItem> Membros { get; set; } = [];
}

public class GrupoMembroItem
{
    public Guid Id { get; set; }
    public string MEM_NOME { get; set; } = string.Empty;
    public string? MEM_INSTAGRAM { get; set; }
    public FuncaoMembro MEM_FUNCAO { get; set; }
    public bool MEM_ATIVO { get; set; }
}
