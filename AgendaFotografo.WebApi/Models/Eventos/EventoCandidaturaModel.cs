namespace AgendaFotografo.WebApi.Models.Eventos;

/// <summary>Entrada do PUT AtualizarCandidatura (plano 25). Datas em "yyyy-MM-dd".</summary>
public class EventoCandidaturaModel
{
    public bool EVE_CANDIDATURA_ABERTA { get; set; }

    /// <summary>false = toda a equipe (função Fotógrafo); true = só os grupos de <see cref="GrupoIds"/>.</summary>
    public bool EVE_CANDIDATURA_SO_GRUPOS { get; set; }

    public DateOnly? EVE_CANDIDATURA_PRAZO { get; set; }
    public int? EVE_CANDIDATURA_VAGAS { get; set; }
    public List<Guid> GrupoIds { get; set; } = [];
}
