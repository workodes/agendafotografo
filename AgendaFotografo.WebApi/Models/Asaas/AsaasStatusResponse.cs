using AgendaFotografo.CrossCutting.Services.Asaas;

namespace AgendaFotografo.WebApi.Models.Asaas;

public class AsaasStatusResponse
{
    public SituacaoAsaas Situacao { get; set; }

    /// <summary>Nulo quando o pagamento está desligado ou a configuração é inválida.</summary>
    public AmbienteAsaas? Ambiente { get; set; }

    /// <summary>Texto pronto para a tela.</summary>
    public string Mensagem { get; set; } = string.Empty;

    /// <summary>Token dos avisos configurado e pagamento válido (plano 37).</summary>
    public bool AvisosLigados { get; set; }

    /// <summary>Bloqueio por falta de pagamento valendo (configuração ligada e pagamento válido).</summary>
    public bool BloqueioLigado { get; set; }

    /// <summary>Quando chegou o último aviso do Asaas; nulo = nenhum.</summary>
    public DateTime? UltimoAvisoEm { get; set; }
}
