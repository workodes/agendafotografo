using System.Linq.Expressions;
using AgendaFotografo.Domain.Entities;
using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Services.Candidaturas;

/// <summary>
/// Ponto único da regra 15 do plano 25: a partir do DIA do evento (<c>EVE_DATA &lt;= hoje</c>), candidatura Aguardando vale como Recusada
/// (quem não foi aprovado até o dia do evento é rejeitado). Calculado na LEITURA, sem rotina em segundo plano e sem gravar em GET. Prazo vencido
/// e fechamento manual só impedem candidaturas novas: não rejeitam ninguém. A versão em memória e a expressão (traduzível pelo EF, exige o
/// <c>Evento</c> navegável) têm a mesma condição e ficam lado a lado.
/// </summary>
public static class CandidaturaRegras
{
    /// <summary>O evento é hoje ou já passou.</summary>
    public static bool Encerrada(DateOnly eventoData, DateOnly hoje) => eventoData <= hoje;

    /// <summary>Situação efetiva (em memória): Aguardando encerrada vira Recusada.</summary>
    public static StatusCandidatura Efetivo(StatusCandidatura status, DateOnly eventoData, DateOnly hoje)
        => status == StatusCandidatura.Aguardando && Encerrada(eventoData, hoje) ? StatusCandidatura.Recusada : status;

    /// <summary>Em consulta: candidatura efetivamente Aguardando (gravada Aguardando e evento depois de hoje).</summary>
    public static Expression<Func<EventoCandidatura, bool>> EfetivamenteAguardando(DateOnly hoje)
        => c => c.ECA_STATUS == StatusCandidatura.Aguardando && c.Evento!.EVE_DATA > hoje;
}
