using Application.StockCategory.Commands.Update;
using FluentValidation;

namespace Application.StockCategory.Validators;

public class UpdateStockCategoryCommandValidator : AbstractValidator<UpdateStockCategoryCommand>
{
    public UpdateStockCategoryCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0).WithMessage("Kateqoriya seçilməyib.");

        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("Kateqoriyanın adını daxil edin.")
            .MaximumLength(100).WithMessage("Kateqoriyanın adı 100 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.Description)
            .MaximumLength(500).WithMessage("Təsvir 500 simvoldan uzun ola bilməz.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.Description));

        RuleFor(x => x.Request.CompanyId)
            .GreaterThan(0).WithMessage("Şirkət seçilməyib.");

        RuleFor(x => x.Request.ParentId)
            .GreaterThan(0).WithMessage("Üst kateqoriya düzgün seçilməyib.")
            .When(x => x.Request.ParentId.HasValue);

        RuleFor(x => x)
            .Must(x => x.Request.ParentId != x.Id)
            .WithMessage("Kateqoriya özünün üst kateqoriyası ola bilməz.");
    }
}