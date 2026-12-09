using FluentValidation;

namespace Application.StockItem.Commands.Update;

public class UpdateStockItemCommandValidator : AbstractValidator<UpdateStockItemCommand>
{
    public UpdateStockItemCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0).WithMessage("Qeyd düzgün seçilməyib.");

        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("Məhsulun adını daxil edin.")
            .MaximumLength(200).WithMessage("Məhsulun adı 200 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.CategoryId)
            .GreaterThan(0).WithMessage("Kateqoriya seçilməyib.");

        RuleFor(x => x.Request.CompanyId)
            .GreaterThan(0).WithMessage("Şirkət seçilməyib.");

        RuleFor(x => x.Request.Type)
            .IsInEnum().WithMessage("Məhsulun növü düzgün deyil.");

        RuleFor(x => x.Request.Unit)
            .IsInEnum().WithMessage("Ölçü vahidi düzgün deyil.");

        RuleFor(x => x.Request.Barcode)
            .MaximumLength(100)
            .When(x => !string.IsNullOrWhiteSpace(x.Request.Barcode))
            .WithMessage("Barkod 100 simvoldan uzun ola bilməz.");
    }
}