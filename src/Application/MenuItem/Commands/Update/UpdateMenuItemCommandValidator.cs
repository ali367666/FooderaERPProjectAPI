using Application.MenuItems.Dtos;
using Domain.Enums;
using FluentValidation;

namespace Application.MenuItems.Commands.Update;

public class UpdateMenuItemCommandValidator : AbstractValidator<UpdateMenuItemCommand>
{
    public UpdateMenuItemCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0);

        RuleFor(x => x.Request.Name)
            .NotEmpty()
            .MaximumLength(150);

        RuleFor(x => x.Request.Description)
            .MaximumLength(1000);

        RuleFor(x => x.Request.Price)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.Request.Portion)
            .MaximumLength(100);

        RuleForEach(x => x.Request.Variants).SetValidator(new MenuItemVariantInputValidator());
        RuleFor(x => x.Request.Variants)
            .Must(v => v is null || v.Select(x => x.Name?.Trim().ToLowerInvariant()).Distinct().Count() == v.Count)
            .WithMessage("Eyni ad iki ölçüdə təkrarlana bilməz.");

        RuleFor(x => x.Request.MenuCategoryId)
            .GreaterThan(0);
        RuleFor(x => x.Request.PreparationType)
            .IsInEnum().WithMessage("PreparationType düzgün seçilməlidir.");

        // The barcode is optional. A company that wants every product coded turns on "Məhsul kodu zorunlu" (RequireProductCode),
        // which OrderPolicyBehavior enforces.
    }
}