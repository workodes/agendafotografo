namespace AgendaFotografo.WebApi.Models.Atividade;

/// <summary>Tipo da ação que a conta fez (plano 29). Valores fixos (trafegam como número no JSON; manter sincronia com o front). Não persistido.</summary>
public enum TipoAtividade
{
    EventoCriado = 1,
    EventoEditado = 2,
    EscalaAdicionada = 3,
    EscalaAlterada = 4,
    PendenciaCriada = 5,
    PendenciaAtualizada = 6,
    ArquivoEnviado = 7,
    ArquivoSubstituido = 8,
    LinkPublicoCriado = 9,
    LinkPublicoAlterado = 10,
    MembroCadastrado = 11,
    MembroEditado = 12,
    OrganizadorCadastrado = 13,
    OrganizadorEditado = 14,
    TipoEventoCriado = 15,
    TipoEventoEditado = 16,
    ChecklistCriado = 17,
    ChecklistEditado = 18,
    GrupoCriado = 19,
    GrupoEditado = 20,
    CandidaturaRespondida = 21,
    CandidaturaFeita = 22
}
