namespace AgendaFotografo.CrossCutting.Services.Asaas;

/// <summary>Ambiente do Asaas. Valores fixos (trafegam como número no JSON do <c>Asaas/Status</c>; manter sincronia com o front).</summary>
public enum AmbienteAsaas
{
    Sandbox = 1,
    Producao = 2
}
