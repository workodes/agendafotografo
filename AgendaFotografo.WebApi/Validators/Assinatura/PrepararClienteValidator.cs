using AgendaFotografo.CrossCutting.FluentValidation.RuleExtensions;
using AgendaFotografo.WebApi.Models.Assinatura;
using FluentValidation;

namespace AgendaFotografo.WebApi.Validators.Assinatura;

public class PrepararClienteValidator : AbstractValidator<PrepararClienteModel>
{
    public PrepararClienteValidator()
    {
        RuleFor(x => x.ASS_CPF_CNPJ!).CpfOuCnpjValido()
            .When(x => !string.IsNullOrWhiteSpace(x.ASS_CPF_CNPJ));
    }
}
