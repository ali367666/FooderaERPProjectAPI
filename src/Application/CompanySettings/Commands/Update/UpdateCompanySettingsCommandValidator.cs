using FluentValidation;

namespace Application.CompanySettings.Commands.Update;

public class UpdateCompanySettingsCommandValidator : AbstractValidator<UpdateCompanySettingsCommand>
{
    public UpdateCompanySettingsCommandValidator()
    {
        RuleFor(x => x.Request.TransparencyLevel)
            .InclusiveBetween(0, 100)
            .When(x => x.Request.TransparencyLevel.HasValue);

        RuleFor(x => x.Request.LoginDisplayName)
            .MaximumLength(100).WithMessage("POS giriş adı 100 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.LoginPanelImageUrl)
            .MaximumLength(500);

        RuleFor(x => x.Request.ReceiptFontSize)
            .GreaterThan(0)
            .When(x => x.Request.ReceiptFontSize.HasValue);

        RuleFor(x => x.Request.CategoryFontSize)
            .GreaterThan(0)
            .When(x => x.Request.CategoryFontSize.HasValue);

        RuleFor(x => x.Request.ServiceChargePercent)
            .InclusiveBetween(0, 100).WithMessage("Servis haqqı faizi 0–100 arasında olmalıdır.")
            .When(x => x.Request.ServiceChargePercent.HasValue);
    }
}
