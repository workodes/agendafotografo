using System.Text.Json.Serialization;
using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Planos;

/// <summary>
/// Cartão de um plano na vitrine pública (<c>GET Plano/Vitrine</c>, anônimo; plano 26). Lista branca: nada além destes campos sai para o
/// público (nunca módulos crus, quantidade de assinantes, ativo, ordem ou textos internos). Nomes C# exatos no JSON.
/// </summary>
public class PlanoVitrineItem
{
    public Guid Id { get; set; }
    public string PLA_NOME { get; set; } = string.Empty;
    public string? PLA_DESCRICAO { get; set; }

    /// <summary>Valor em reais (0 = "Grátis"), só exibição (sem cobrança).</summary>
    public decimal PLA_VALOR { get; set; }

    /// <summary>1 Mensal, 2 Anual.</summary>
    public RecorrenciaPlano PLA_RECORRENCIA { get; set; }

    public bool PLA_DESTAQUE { get; set; }

    /// <summary>Verdadeiro no plano Gratuito (conta de fotógrafo grátis: sem teste, CPF/CNPJ obrigatório).</summary>
    public bool Gratuito { get; set; }

    /// <summary>Verdadeiro no plano do autocadastro (o que vale quando o <c>/sign-up</c> não traz plano).</summary>
    public bool Padrao { get; set; }

    /// <summary>Dias do teste grátis (<c>Teste:DiasGratis</c>) quando o plano tem teste (valor maior que 0 e não Gratuito); senão nulo.</summary>
    public int? DiasGratis { get; set; }

    /// <summary>
    /// Linhas do cartão, já na ordem: nos planos com módulos, <c>PlanosPadrao.TextoBaseVitrine</c> e os módulos liberados na ordem do enum
    /// (texto da landing do módulo ou o nome dele); no Gratuito, <c>PlanosPadrao.ItensVitrineGratuito</c>.
    /// </summary>
    public IReadOnlyList<string> Itens { get; set; } = [];

    /// <summary>Só na lista do upgrade do Gratuito (plano 37): a conta entraria bloqueada neste plano. Nulo (fora do JSON) na vitrine.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? BloqueadoAtePagar { get; set; }

    /// <summary>
    /// Cópia para a lista do upgrade: sem os dias grátis para quem já usou o teste (plano 35) e com o <see cref="BloqueadoAtePagar"/>
    /// (plano 37). O item original é o do cache e não muda.
    /// </summary>
    public PlanoVitrineItem ParaUpgrade(bool testeUsado, bool bloqueadoAtePagar)
    {
        var copia = (PlanoVitrineItem)MemberwiseClone();
        if (testeUsado) copia.DiasGratis = null;
        copia.BloqueadoAtePagar = bloqueadoAtePagar;
        return copia;
    }
}
