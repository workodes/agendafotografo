using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Fotografo;

/// <summary>Vaga (candidatura aberta) visível para a conta, lista branca (plano 25). Nomes C# exatos no JSON.</summary>
public class VagaItem
{
    public Guid EventoId { get; set; }
    public string EVE_NOME { get; set; } = string.Empty;

    /// <summary>"yyyy-MM-dd".</summary>
    public DateOnly EVE_DATA { get; set; }

    /// <summary>"HH:mm:ss" ou nulo ("a confirmar").</summary>
    public TimeOnly? EVE_HORA { get; set; }
    public string EVE_CIDADE { get; set; } = string.Empty;
    public string? EVE_LOCAL { get; set; }
    public string TipoEventoNome { get; set; } = string.Empty;
    public string CoordenadorNome { get; set; } = string.Empty;
    public DateOnly? EVE_CANDIDATURA_PRAZO { get; set; }
    public int? EVE_CANDIDATURA_VAGAS { get; set; }

    /// <summary>1 Aguardando, 2 Aprovada, 3 Recusada; nulo = ainda não se candidatou.</summary>
    public StatusCandidatura? MinhaCandidatura { get; set; }

    /// <summary>A conta já está na escala do evento (o card leva ao detalhe da escala).</summary>
    public bool Escalado { get; set; }
}

/// <summary>Detalhe da vaga: os campos do item mais Informações e flyer (lista branca).</summary>
public class VagaEventoModel : VagaItem
{
    public string? EVE_INFORMACOES { get; set; }
    public bool TemFlyer { get; set; }
}
