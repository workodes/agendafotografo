namespace AgendaFotografo.Domain.Constants;

/// <summary>
/// Planos criados pelo Seed (planos 24 e 26), com Id fixo, a lista dos módulos sempre liberados para quem tem plano (só texto, para a tela)
/// e os textos fixos da vitrine da landing (plano 26). Os nomes só valem na criação pelo Seed: plano que já existe é renomeado pelo Admin.
/// </summary>
public static class PlanosPadrao
{
    /// <summary>
    /// "Organizador completo" (o antigo "Coordenador completo"; o nome C# foi mantido): todos os módulos liberáveis. É o plano do
    /// autocadastro e o padrão do Admin; não pode ser excluído nem inativado e sempre aparece na vitrine.
    /// </summary>
    public static readonly Guid CoordenadorCompletoId = new("10fdfc2c-7036-40c6-9aef-3f85413ac04b");

    /// <summary>"Fotógrafo pago": só a Visão da semana, além da base.</summary>
    public static readonly Guid FotografoId = new("5e0e637e-098f-4270-be5e-00d291fa5d66");

    /// <summary>
    /// "Gratuito" (plano 26): a conta de fotógrafo grátis (<c>ASS_TIPO = 2</c>, role Fotografo). Invariante: <c>ASS_TIPO = 2</c> se e somente
    /// se <c>ASS_PLANO_ID = GratuitoId</c>. Não é excluído nem inativado, o valor é sempre 0 e não tem módulos (não passa pelo filtro de módulos).
    /// </summary>
    public static readonly Guid GratuitoId = new("5119c45f-c863-4c58-96ca-f9036ebcf927");

    public const string GratuitoNome = "Gratuito";
    public const string CoordenadorCompletoNome = "Organizador completo";
    public const string FotografoNome = "Fotógrafo pago";

    /// <summary>O que todo plano tem, sem caixa na tela (sem isso não dá para criar evento).</summary>
    public static readonly IReadOnlyList<string> ModulosBase =
    [
        "Agenda e ficha do evento (escala e arquivos)",
        "Pendências e checklist padrão",
        "Equipe",
        "Organizadores",
        "Tipos de evento",
        "Eventos de outras equipes"
    ];

    /// <summary>O que todo plano do tipo Individual tem, sem caixa na tela (plano 30: sem equipe, organizadores nem tipos de evento).</summary>
    public static readonly IReadOnlyList<string> ModulosBaseIndividual =
    [
        "Agenda e ficha do evento (local, rota e arquivos)",
        "Pendências e checklist padrão",
        "Eventos de outras equipes"
    ];

    /// <summary>Primeira linha do cartão dos planos Individuais com módulos na vitrine (plano 30).</summary>
    public const string TextoBaseVitrineIndividual = "Agenda, ficha do evento e pendências";

    /// <summary>Primeira linha do cartão dos planos com módulos na vitrine (a base, que todo plano tem).</summary>
    public const string TextoBaseVitrine = "Agenda, escala, pendências e cadastros da equipe";

    /// <summary>Linhas fixas do cartão do Gratuito na vitrine (o Gratuito não tem módulos).</summary>
    public static readonly IReadOnlyList<string> ItensVitrineGratuito =
    [
        "Agenda com os eventos em que você for escalado",
        "Ficha do evento com local, rota, flyer e contato do organizador",
        "Grátis, sem prazo e sem cartão"
    ];
}
