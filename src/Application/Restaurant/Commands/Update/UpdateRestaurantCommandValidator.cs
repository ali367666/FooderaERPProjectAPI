using FluentValidation;

public class UpdateRestaurantCommandValidator : AbstractValidator<UpdateRestaurantCommand>
{
    public UpdateRestaurantCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0).WithMessage("Filial seçilməyib.");

        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("Filialın adını daxil edin.")
            .MaximumLength(100).WithMessage("Filialın adı 100 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.CompanyId)
            .GreaterThan(0).WithMessage("Şirkət seçilməyib.");

        RuleFor(x => x.Request.Phone)
            .MaximumLength(20).When(x => !string.IsNullOrWhiteSpace(x.Request.Phone));

        RuleFor(x => x.Request.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Request.Email));
    }
}