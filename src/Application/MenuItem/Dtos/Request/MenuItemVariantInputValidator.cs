using FluentValidation;

namespace Application.MenuItems.Dtos;

public class MenuItemVariantInputValidator : AbstractValidator<MenuItemVariantInput>
{
    public MenuItemVariantInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Ölçünün adı yazılmalıdır.").MaximumLength(100);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("Ölçünün qiyməti mənfi ola bilməz.");
        RuleFor(x => x.Factor).InclusiveBetween(0.01m, 100m).WithMessage("Əmsal 0,01 ilə 100 arasında olmalıdır.");
    }
}
