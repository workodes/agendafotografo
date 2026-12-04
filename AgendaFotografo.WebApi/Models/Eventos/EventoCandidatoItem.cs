using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Eventos;

/// <summary>Candidato de um evento (plano 25), visto pelo coordenador. Nunca traz documento nem contato do membro.</summary>
public class EventoCandidatoItem
{
    /// <summary>Id da candidatura.</summary>
    public Guid Id { get; set; }
    public Guid MembroId { get; set; }
    public string MEM_NOME { get; set; } = string.Empty;
    public string? MEM_INSTAGRAM { get; set; }
    public FuncaoMembro MEM_FUNCAO { get; set; }
    public bool MEM_ATIVO { get; set; }

    /// <summary>1 Aguardando, 2 Aprovada, 3 Recusada.</summary>
    public StatusCandidatura ECA_STATUS { get; set; }

    /// <summary>Quando se candidatou (ISO 8601).</summary>
    public DateTime? CandidatadoEm { get; set; }

    /// <summary>O membro está na escala do evento.</summary>
    public bool Escalado { get; set; }

    /// <summary>Outros eventos não cancelados da mesma data e hora em que o membro está escalado (alerta de conflito).</summary>
    public List<EventoResumo> OutrosEventos { get; set; } = [];
}

/// <summary>Entrada opcional do POST AprovarCandidato.</summary>
public class EventoCandidatoAprovarModel
{
    /// <summary>Opcional, até 150 caracteres.</summary>
    public string? EVM_POSICAO { get; set; }
}
