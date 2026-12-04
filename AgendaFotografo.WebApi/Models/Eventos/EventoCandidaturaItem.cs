namespace AgendaFotografo.WebApi.Models.Eventos;

/// <summary>Saída do GET Candidatura e do PUT AtualizarCandidatura (plano 25): abertura do evento e contadores dos candidatos.</summary>
public class EventoCandidaturaItem
{
    public bool EVE_CANDIDATURA_ABERTA { get; set; }
    public bool EVE_CANDIDATURA_SO_GRUPOS { get; set; }
    public DateOnly? EVE_CANDIDATURA_PRAZO { get; set; }
    public int? EVE_CANDIDATURA_VAGAS { get; set; }
    public List<Guid> GrupoIds { get; set; } = [];
    public int Aguardando { get; set; }
    public int Aprovadas { get; set; }
    public int Recusadas { get; set; }
}
