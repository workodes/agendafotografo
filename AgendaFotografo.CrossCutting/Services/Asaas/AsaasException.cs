namespace AgendaFotografo.CrossCutting.Services.Asaas;

/// <summary>O que deu errado numa chamada ao Asaas (uso interno da API; não trafega no JSON).</summary>
public enum AsaasTipoErro
{
    /// <summary>Sem chave ou configuração que não passou na conferência: nada foi enviado.</summary>
    Configuracao = 1,

    /// <summary>400: <see cref="Exception.Message"/> traz a <c>description</c> devolvida pelo Asaas.</summary>
    RequisicaoInvalida = 2,

    /// <summary>401.</summary>
    ChaveRecusada = 3,

    /// <summary>403.</summary>
    AcessoNegado = 4,

    /// <summary>429. Não há repetição automática.</summary>
    LimiteAtingido = 5,

    /// <summary>Tempo esgotado, rede, 5xx, resposta 2xx ilegível ou qualquer outra resposta.</summary>
    SemResposta = 6,

    /// <summary>404 ou cliente marcado como excluído, inclusive o confirmado por consulta depois de um 400 (plano 32).</summary>
    NaoEncontrado = 7
}

public class AsaasException(AsaasTipoErro tipo, string mensagem, int? codigoHttp = null) : Exception(mensagem)
{
    public AsaasTipoErro Tipo { get; } = tipo;

    /// <summary>Código HTTP devolvido pelo Asaas; nulo quando não houve resposta.</summary>
    public int? CodigoHttp { get; } = codigoHttp;

    /// <summary>Código HTTP da consulta feita depois de um 400 na atualização; nulo se não houve consulta ou resposta.</summary>
    public int? CodigoConsulta { get; init; }
}
