using AgendaFotografo.CrossCutting.Services.Asaas;

namespace AgendaFotografo.WebApi.Models.Asaas;

public class AsaasStatusResponse
{
    public SituacaoAsaas Situacao { get; set; }

    /// <summary>Nulo quando o pagamento está desligado ou a configuração é inválida.</summary>
    public AmbienteAsaas? Ambiente { get; set; }

    /// <summary>Texto pronto para a tela.</summary>
    public string Mensagem { get; set; } = string.Empty;
}
