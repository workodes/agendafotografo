namespace AgendaFotografo.WebApi.Models.UpgradePlano;

/// <summary>
/// Entrada do <c>UpgradePlano/Trocar</c> (plano 27): o plano escolhido no modal da conta Gratuito. Vazio = 400 "Escolha o plano.". O plano é
/// sempre reconferido no banco (ativo, na landing, Individual e que não seja o Gratuito); o assinante nunca vem do body.
/// </summary>
public class TrocarPlanoModel
{
    public Guid? PlanoId { get; set; }
}
