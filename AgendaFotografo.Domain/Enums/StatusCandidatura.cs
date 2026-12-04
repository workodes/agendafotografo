namespace AgendaFotografo.Domain.Enums;

/// <summary>Situação da candidatura a um evento (plano 25). Valores fixos (número no JSON, int no banco).</summary>
public enum StatusCandidatura
{
    Aguardando = 1,
    Aprovada = 2,
    Recusada = 3
}
