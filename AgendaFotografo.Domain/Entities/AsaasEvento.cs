namespace AgendaFotografo.Domain.Entities;

/// <summary>
/// Aviso (webhook) recebido do Asaas (plano 34). O aviso é só uma campainha: guarda qual conta mudou, <b>nunca o conteúdo</b> (ele traz final e
/// token do cartão). "Recebido em" é o <c>CreatedAt</c>. O código do aviso e o do cliente nunca vão a logs nem saem em respostas.
/// </summary>
public class AsaasEvento : BaseEntity
{
    /// <summary>Código do aviso no Asaas; único, para o reenvio não gravar duas vezes.</summary>
    public string AEV_CODIGO { get; set; } = string.Empty;

    /// <summary>Tipo do aviso, só para consulta: o código não decide nada por ele. Vazio quando não veio.</summary>
    public string AEV_TIPO { get; set; } = string.Empty;

    /// <summary>Código do cliente no Asaas (<c>cus_...</c>).</summary>
    public string? AEV_CLIENTE { get; set; }

    /// <summary>Data informada pelo Asaas; só informativa.</summary>
    public DateTime? AEV_DATA { get; set; }

    /// <summary>Nulo = pendente.</summary>
    public DateTime? AEV_PROCESSADO_EM { get; set; }

    /// <summary>Quantas vezes o processamento falhou.</summary>
    public int AEV_TENTATIVAS { get; set; }

    /// <summary>Quando tentar de novo. Nulo = já.</summary>
    public DateTime? AEV_PROXIMA_TENTATIVA { get; set; }

    /// <summary>Nome curto do erro, nunca a mensagem.</summary>
    public string? AEV_ERRO { get; set; }
}
