namespace AgendaFotografo.WebApi.Attributes;

/// <summary>
/// Marca um controller ou uma action como recurso de equipe, só do plano do tipo Organizador (plano 30). O <see cref="ModuloPlanoFilter"/>
/// (global) responde 403 em texto com a <see cref="Mensagem"/> pronta quando o usuário com role Assinante está em plano Individual.
/// A mensagem é escolhida por recurso, com a concordância certa (ex.: "Organizadores não estão disponíveis no seu plano.").
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class SomenteOrganizadorAttribute(string mensagem) : Attribute
{
    public string Mensagem { get; } = mensagem;
}
