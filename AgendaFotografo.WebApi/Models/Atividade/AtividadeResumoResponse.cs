namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>Cartões e gráfico semanal da tela "Uso das contas" (plano 29). Só contas ativas.</summary>
public class AtividadeResumoResponse
{
    public DateOnly Hoje { get; set; }
    public AtividadeResumoTipo Coordenadores { get; set; } = new();
    public AtividadeResumoTipo FotografosPagos { get; set; } = new();
    public AtividadeResumoGratuito Gratuitos { get; set; } = new();

    /// <summary>As 8 últimas semanas (segunda a domingo), da mais antiga à atual.</summary>
    public List<AtividadeSemana> Semanas { get; set; } = [];
}

/// <summary>Cartão de coordenadores ou fotógrafos pagos: de um total, quantos agiram em até 7 dias (Usando), em até 30 (Usando + Esfriando) e quantos estão parados.</summary>
public class AtividadeResumoTipo
{
    public int Total { get; set; }
    public int Com7Dias { get; set; }
    public int Com30Dias { get; set; }
    public int Paradas { get; set; }
}

/// <summary>Cartão dos gratuitos: de um total, quantos se candidataram nos últimos 30 dias.</summary>
public class AtividadeResumoGratuito
{
    public int Total { get; set; }
    public int Com30Dias { get; set; }
}

/// <summary>Contas distintas com alguma ação na semana que começa em <see cref="Inicio"/> (uma segunda-feira), por tipo de conta.</summary>
public class AtividadeSemana
{
    public DateOnly Inicio { get; set; }
    public int Coordenadores { get; set; }
    public int FotografosPagos { get; set; }
    public int Gratuitos { get; set; }
}
