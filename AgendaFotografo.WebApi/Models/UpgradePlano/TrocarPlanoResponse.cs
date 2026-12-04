namespace AgendaFotografo.WebApi.Models.UpgradePlano;

/// <summary>Resposta do <c>UpgradePlano/Trocar</c> (plano 27).</summary>
public class TrocarPlanoResponse
{
    public string PlanoNome { get; set; } = string.Empty;

    /// <summary>Dias do teste grátis aplicado na troca; nulo se o plano não tem teste (valor 0).</summary>
    public int? DiasGratis { get; set; }
}
