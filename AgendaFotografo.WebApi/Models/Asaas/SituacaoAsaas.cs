namespace AgendaFotografo.WebApi.Models.Asaas;

/// <summary>Resultado da verificação da conexão (plano 31). Valores fixos (trafegam como número no JSON; manter sincronia com o front).</summary>
public enum SituacaoAsaas
{
    Desligado = 1,
    Conectado = 2,
    ConfiguracaoInvalida = 3,
    ChaveRecusada = 4,
    AcessoNegado = 5,
    LimiteAtingido = 6,
    SemResposta = 7
}
