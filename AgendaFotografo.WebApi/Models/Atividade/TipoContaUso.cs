namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>Tipo da conta na tela "Uso das contas" (plano 29). Valores fixos (trafegam como número no JSON; manter sincronia com o front). Não persistido.</summary>
public enum TipoContaUso
{
    /// <summary>ASS_TIPO = 1 com plano do tipo Organizador (ou plano nulo).</summary>
    Coordenador = 1,

    /// <summary>ASS_TIPO = 1 com plano do tipo Individual.</summary>
    FotografoPago = 2,

    /// <summary>ASS_TIPO = 2 (plano Gratuito).</summary>
    Gratuito = 3
}
