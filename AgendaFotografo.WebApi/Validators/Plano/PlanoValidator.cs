using AgendaFotografo.Domain.Enums;
using AgendaFotografo.WebApi.Models.Planos;
using AgendaFotografo.WebApi.Services.Planos;
using AgendaFotografo.WebApi.Validators.Financeiro;
using FluentValidation;

namespace AgendaFotografo.WebApi.Validators.Plano;

/// <summary>Validação do formato da ficha do plano (plano 24). O nome único é checado no controller (consulta ao banco).</summary>
public class PlanoValidator : AbstractValidator<PlanoModel>
{
    public PlanoValidator()
    {
        RuleFor(x => x.PLA_NOME).NotEmpty().WithMessage("Nome é obrigatório")
            .MaximumLength(100).WithMessage("Nome deve ter no máximo 100 caracteres");
        RuleFor(x => x.PLA_VALOR).ValorEmReaisOuZero();
        RuleFor(x => x.PLA_RECORRENCIA).IsInEnum().WithMessage("Recorrência inválida");
        RuleFor(x => x.PLA_TIPO).IsInEnum().WithMessage("Tipo do plano inválido");
        RuleFor(x => x.PLA_DESCRICAO).MaximumLength(300).WithMessage("Descrição deve ter no máximo 300 caracteres");
        RuleFor(x => x.PLA_ORDEM).InclusiveBetween(0, 999).WithMessage("Ordem deve estar entre 0 e 999");

        RuleForEach(x => x.Modulos).ChildRules(m =>
        {
            m.RuleFor(i => i.PLM_MODULO).IsInEnum().WithMessage("Módulo inválido.");
            m.RuleFor(i => i.PLM_TEXTO_LANDING).MaximumLength(150)
                .WithMessage("Texto do módulo na landing deve ter no máximo 150 caracteres");
        });

        RuleFor(x => x.Modulos)
            .Must(lista => lista.Select(i => i.PLM_MODULO).Distinct().Count() == lista.Count)
            .WithMessage("Módulo repetido.");

        // Plano 30: plano Individual (inclusive o Gratuito) não pode ter módulo de equipe (só do tipo Organizador)
        RuleFor(x => x.Modulos).Custom((lista, ctx) =>
        {
            if (ctx.InstanceToValidate.PLA_TIPO != TipoPlano.Individual) return;
            foreach (var item in lista.Where(i => ModulosCatalogo.SoOrganizador.Contains(i.PLM_MODULO)).OrderBy(i => (int)i.PLM_MODULO))
                ctx.AddFailure($"{ModulosCatalogo.Nome(item.PLM_MODULO)} é só do plano Organizador.");
        });
    }
}
