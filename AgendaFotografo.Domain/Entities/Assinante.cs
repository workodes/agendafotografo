using AgendaFotografo.Domain.Enums;

namespace AgendaFotografo.Domain.Entities;

/// <summary>Assinante (coordenador da equipe de fotógrafos). É o tenant: todo dado de negócio pertence a um assinante.</summary>
public class Assinante : BaseEntity
{
    public string ASS_NOME { get; set; } = string.Empty;
    public string? ASS_CPF_CNPJ { get; set; }
    public string ASS_EMAIL { get; set; } = string.Empty;
    public string? ASS_TELEFONE { get; set; }

    /// <summary>Quando falso, o assinante está bloqueado: o login é negado e a sessão dos usuários dele cai.</summary>
    public bool ASS_ATIVO { get; set; } = true;

    /// <summary>Último dia do teste grátis (sem hora, vale até o fim do dia). Nulo = sem prazo.</summary>
    public DateOnly? ASS_TESTE_ATE { get; set; }

    /// <summary>A conta já teve teste grátis (plano 35). Vira verdadeiro sempre que <c>ASS_TESTE_ATE</c> é preenchido e nunca volta a falso.</summary>
    public bool ASS_TESTE_USADO { get; set; }

    /// <summary>Último e-mail de acesso enviado (tipo + data de referência), para não repetir (plano 35).</summary>
    public string? ASS_ULTIMO_AVISO { get; set; }

    /// <summary>Quem criou o assinante: o Admin (padrão) ou o próprio coordenador pelo autocadastro.</summary>
    public OrigemAssinante ASS_ORIGEM { get; set; } = OrigemAssinante.Admin;

    /// <summary>
    /// Tipo da conta (plano 24): 1 = conta com plano (coordenador ou fotógrafo pago, role Assinante); 2 = Gratuito (só vê a agenda da
    /// escala, role Fotografo). O nome do enum foi mantido.
    /// </summary>
    public TipoAssinante ASS_TIPO { get; set; } = TipoAssinante.Coordenador;

    /// <summary>
    /// Plano da conta (planos 24 e 26). No Gratuito é o <c>PlanosPadrao.GratuitoId</c> (invariante: ASS_TIPO = 2 se e somente se
    /// ASS_PLANO_ID = GratuitoId). Nulo só na janela entre a migration e o Seed, que liga cada conta ao plano certo (sem plano = só a base).
    /// </summary>
    public Guid? ASS_PLANO_ID { get; set; }
    public Plano? Plano { get; set; }

    /// <summary>Código do cliente no Asaas (<c>cus_...</c>, plano 32). Gravado só pelo servidor e nunca devolvido pela API.</summary>
    public string? ASS_ASAAS_CLIENTE { get; set; }

    /// <summary>
    /// Ambiente do Asaas em que o código vale (1 Sandbox, 2 Produção; enum <c>AmbienteAsaas</c> do CrossCutting, que o Domain não referencia).
    /// Código de outro ambiente é tratado como inexistente.
    /// </summary>
    public int? ASS_ASAAS_AMBIENTE { get; set; }
}
