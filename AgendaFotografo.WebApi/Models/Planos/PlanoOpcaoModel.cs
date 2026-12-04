namespace AgendaFotografo.WebApi.Models.Planos;

/// <summary>Item do combo de planos (<c>Plano/Opcoes</c>, plano 26). Nomes C# exatos no JSON.</summary>
public class PlanoOpcaoModel
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;

    /// <summary>Verdadeiro no plano Gratuito (a conta vira Gratuito: role Fotografo, exige CPF/CNPJ).</summary>
    public bool Gratuito { get; set; }
}
