using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.WebApi.Models.Auth;

/// <summary>Resposta do <c>GET Auth/Modulos</c> (plano 24): plano e módulos liberados do usuário logado (números do enum <see cref="ModuloPlano"/>).</summary>
public class ModulosUsuarioResponse
{
    /// <summary>Nome do plano; nulo = conta sem plano (só a base).</summary>
    public string? PlanoNome { get; set; }
    public ModuloPlano[] Modulos { get; set; } = [];

    /// <summary>Tipo do plano (plano 30; <see cref="TipoPlano"/>: 1 Individual, 2 Organizador). Assinante sem plano = Organizador.</summary>
    public TipoPlano? PlanoTipo { get; set; }

    /// <summary>Plano 33: o pagamento está configurado no servidor.</summary>
    public bool PagamentoDisponivel { get; set; }

    /// <summary>Bloqueada por falta de pagamento (plano 35). Falso para Admin, Fotografo e com o bloqueio desligado.</summary>
    public bool AcessoBloqueado { get; set; }

    /// <summary>Número do enum; nulo sem aviso.</summary>
    public AcessoAviso? AcessoAviso { get; set; }

    /// <summary>Último dia liberado ("AAAA-MM-DD"), nunca anterior a hoje; nulo se bloqueada ou sem prazo.</summary>
    public DateOnly? AcessoAte { get; set; }
}
