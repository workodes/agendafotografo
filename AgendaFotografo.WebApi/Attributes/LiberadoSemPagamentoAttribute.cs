namespace AgendaFotografo.WebApi.Attributes;

/// <summary>
/// Marca o que o Assinante bloqueado por falta de pagamento continua usando (plano 35). Sem este atributo, todo endpoint autenticado que a
/// role Assinante alcança responde 402 para a conta bloqueada (<see cref="AcessoContaFilter"/>): endpoint novo nasce bloqueado.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class LiberadoSemPagamentoAttribute : Attribute
{
    /// <summary>Liberado só no plano do tipo Individual (o Organizador bloqueado continua em 402).</summary>
    public bool SomenteIndividual { get; init; }
}
