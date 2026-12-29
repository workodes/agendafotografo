using AgendaFotografo.Domain.Constants;

namespace AgendaFotografo.WebApi.Services.Assinantes;

/// <summary>
/// Ponto único da regra do teste grátis. A data "teste até" não tem hora e vale até o fim do dia; o dia do cadastro conta como o 1º dia.
/// "Hoje" é sempre passado por quem chama (<c>DateOnly.FromDateTime(DateTime.Now)</c>; o Dockerfile fixa TZ=America/Sao_Paulo).
/// O bloqueio por prazo vencido não é decidido aqui: é do <see cref="AcessoConta"/> (plano 35), desligado por padrão.
/// </summary>
public static class TesteGratis
{
    public const int DiasGratisPadrao = 15;

    /// <summary>Lê <c>Teste:DiasGratis</c>; ausente, inválido ou menor que 1 vale <see cref="DiasGratisPadrao"/>.</summary>
    public static int ObterDiasGratis(IConfiguration configuration)
        => int.TryParse(configuration["Teste:DiasGratis"], out var dias) && dias >= 1 ? dias : DiasGratisPadrao;

    /// <summary>
    /// Plano 26: só plano com valor maior que 0 e que não seja o Gratuito dá teste no autocadastro (plano de valor 0 = sem teste). Vale para
    /// o cadastro (<c>AuthController</c>) e para o <c>DiasGratis</c> da vitrine.
    /// </summary>
    public static bool PlanoTemTeste(Guid planoId, decimal valor) => valor > 0 && planoId != PlanosPadrao.GratuitoId;

    /// <summary>
    /// Primeira cobrança da assinatura (planos 33 e 36): a maior data entre hoje, o dia seguinte ao fim do teste e o "pago até" da conta
    /// (quem cancela e volta não paga o mesmo mês duas vezes). Teste nulo = conta sem prazo, que não assina.
    /// </summary>
    /// <param name="pagoAte">Maior "pago até" da conta no ambiente em uso; nulo = nada pago.</param>
    public static DateOnly? PrimeiraCobranca(DateOnly? testeAte, DateOnly hoje, DateOnly? pagoAte)
    {
        if (testeAte is not { } fim) return null;
        var data = fim >= hoje ? fim.AddDays(1) : hoje;
        return pagoAte > data ? pagoAte : data;
    }

    /// <summary>
    /// A data de teste de quem passa do Gratuito para um plano (planos 27 e 35): quem já usou recebe ontem (nunca nulo, que seria "Sem
    /// prazo"); plano com teste dá os dias; plano sem teste fica "Sem prazo". Usado pela troca e pelo aviso de "entra bloqueado" (plano 37).
    /// </summary>
    public static DateOnly? TesteAoPassarDoGratuito(bool usado, Guid planoId, decimal valor, DateOnly hoje, int dias)
        => usado ? hoje.AddDays(-1) : PlanoTemTeste(planoId, valor) ? CalcularTesteAte(hoje, dias) : null;

    /// <summary>Último dia do teste: hoje + (dias - 1).</summary>
    public static DateOnly CalcularTesteAte(DateOnly hoje, int dias) => hoje.AddDays(dias - 1);

    /// <summary>Nulo = sem prazo; senão (teste até - hoje) + 1, nunca menor que 0 (0 = teste encerrado).</summary>
    public static int? DiasRestantes(DateOnly? testeAte, DateOnly hoje)
        => testeAte is null ? null : Math.Max(0, testeAte.Value.DayNumber - hoje.DayNumber + 1);
}
