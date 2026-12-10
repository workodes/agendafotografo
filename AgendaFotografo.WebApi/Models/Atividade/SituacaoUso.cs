namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>Selo de uso da conta (plano 29). Valores fixos (trafegam como número no JSON; manter sincronia com o front). Não persistido; nulo no Gratuito.</summary>
public enum SituacaoUso
{
    /// <summary>Última ação há até 7 dias.</summary>
    Usando = 1,

    /// <summary>Última ação de 8 a 30 dias atrás.</summary>
    Esfriando = 2,

    /// <summary>Última ação há mais de 30 dias ou nenhuma ação.</summary>
    Parado = 3
}
