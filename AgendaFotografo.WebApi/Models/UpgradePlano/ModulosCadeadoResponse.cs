using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.UpgradePlano;

/// <summary>
/// Módulos marcados no plano Gratuito, que o menu da conta Gratuito mostra com cadeado (<c>GET UpgradePlano/Modulos</c>, plano 27). Marcar não
/// libera o uso. Ordenados pelo valor numérico do enum.
/// </summary>
public class ModulosCadeadoResponse
{
    public string? PlanoNome { get; set; }
    public List<ModuloPlano> ModulosComCadeado { get; set; } = [];
}
