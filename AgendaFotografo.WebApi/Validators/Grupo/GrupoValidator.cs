using AgendaFotografo.WebApi.Models.Cadastros;
using FluentValidation;

namespace AgendaFotografo.WebApi.Validators.Grupo;

/// <summary>Validação do formato da ficha. Nome duplicado e membros são checados no controller (consulta ao banco).</summary>
public class GrupoValidator : AbstractValidator<GrupoModel>
{
    public GrupoValidator()
    {
        RuleFor(x => x.GRU_NOME).NotEmpty().WithMessage("Nome é obrigatório")
            .MaximumLength(60).WithMessage("Nome deve ter no máximo 60 caracteres");
        RuleFor(x => x.MembroIds).Must(l => l.Count <= 500).WithMessage("Grupo com membros demais.");
    }
}
