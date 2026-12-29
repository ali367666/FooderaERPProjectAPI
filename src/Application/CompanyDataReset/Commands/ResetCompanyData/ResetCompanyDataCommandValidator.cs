using FluentValidation;

namespace Application.CompanyDataReset.Commands.ResetCompanyData;

public class ResetCompanyDataCommandValidator : AbstractValidator<ResetCompanyDataCommand>
{
    public ResetCompanyDataCommandValidator()
    {
        RuleFor(x => x.Request.CompanyId).GreaterThan(0).WithMessage("Şirkət seçin.");
        RuleFor(x => x.Request).Must(r => r.Operations || r.Catalogs || r.Full).WithMessage("Nəyin silinəcəyini seçin.");
        RuleFor(x => x.Request.ConfirmName).NotEmpty().WithMessage("Təsdiq üçün şirkətin adını yazın.");
    }
}
