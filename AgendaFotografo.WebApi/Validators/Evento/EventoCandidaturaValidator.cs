using AgendaFotografo.WebApi.Models.Eventos;
using FluentValidation;

namespace AgendaFotografo.WebApi.Validators.Evento;

/// <summary>Validação do formato da abertura de candidaturas. Evento cancelado/passado, prazo e grupos são checados no controller.</summary>
public class EventoCandidaturaValidator : AbstractValidator<EventoCandidaturaModel>
{
    public EventoCandidaturaValidator()
    {
        RuleFor(x => x.EVE_CANDIDATURA_VAGAS!.Value)
            .InclusiveBetween(1, 99).WithMessage("Vagas deve ficar entre 1 e 99.")
            .When(x => x.EVE_CANDIDATURA_VAGAS.HasValue);

        RuleFor(x => x.GrupoIds).Must(l => l.Count <= 200).WithMessage("Grupos demais.");

        RuleFor(x => x.GrupoIds).Must(l => l.Count > 0).WithMessage("Escolha ao menos um grupo.")
            .When(x => x.EVE_CANDIDATURA_ABERTA && x.EVE_CANDIDATURA_SO_GRUPOS);
    }
}
