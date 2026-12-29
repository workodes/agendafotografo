namespace AgendaFotografo.WebApi.Models.Assinantes;

/// <summary>Filtro "Pagamento" da lista de assinantes (plano 37; parâmetro <c>pagamento</c> do <c>Assinante/Listar</c>).</summary>
public enum FiltroPagamento
{
    EmAtraso = 1,

    /// <summary>Bloqueadas por pagamento ou, com o bloqueio desligado, as que serão.</summary>
    Bloqueadas = 2,
    SemPrazo = 3,
    ComPendencia = 4
}
