using AgendaFotografo.CrossCutting.FluentValidation.RuleExtensions;
using AgendaFotografo.WebApi.Models.Assinatura;
using AgendaFotografo.WebApi.Services.Asaas;
using FluentValidation;

namespace AgendaFotografo.WebApi.Validators.Assinatura;

/// <summary>
/// Formato do documento, do telefone e do endereço (plano 33). O endereço é tudo ou nada: preenchido um campo, os obrigatórios precisam vir.
/// Cada parte é conferida só quando usada: o documento no preparo do cliente (conta sem documento), e a falta de telefone e endereço só
/// importa quando há Checkout a abrir (serviço <c>Assinaturas</c>).
/// </summary>
public class AssinarValidator : AbstractValidator<AssinarModel>
{
    public const string MsgFaltaContato = "Informe telefone e endereço para continuar.";
    public const string MsgTelefone = "Telefone inválido. Informe o DDD e o número.";

    public AssinarValidator()
    {
        RuleFor(x => x.ASS_CPF_CNPJ!).CpfOuCnpjValido().When(x => !string.IsNullOrWhiteSpace(x.ASS_CPF_CNPJ));
        RuleFor(x => x.Telefone!).Must(t => AsaasClientes.TelefoneComDdd(t) is not null).WithMessage(MsgTelefone)
            .When(x => !string.IsNullOrWhiteSpace(x.Telefone));

        When(TemAlgumCampoDeEndereco, () =>
        {
            RuleFor(x => x.Cep).NotEmpty().WithMessage(MsgFaltaContato);
            RuleFor(x => x.Endereco).NotEmpty().WithMessage(MsgFaltaContato)
                .MaximumLength(200).WithMessage("O endereço deve ter no máximo 200 caracteres");
            RuleFor(x => x.Numero).NotEmpty().WithMessage(MsgFaltaContato)
                .MaximumLength(10).WithMessage("O número deve ter no máximo 10 caracteres");
            RuleFor(x => x.Bairro).NotEmpty().WithMessage(MsgFaltaContato)
                .MaximumLength(100).WithMessage("O bairro deve ter no máximo 100 caracteres");
            RuleFor(x => x.Complemento).MaximumLength(100).WithMessage("O complemento deve ter no máximo 100 caracteres");
            RuleFor(x => x.Cep!).CepValido().When(x => !string.IsNullOrWhiteSpace(x.Cep));
        });
    }

    public static bool TemAlgumCampoDeEndereco(AssinarModel x) =>
        new[] { x.Cep, x.Endereco, x.Numero, x.Complemento, x.Bairro }.Any(v => !string.IsNullOrWhiteSpace(v));
}
