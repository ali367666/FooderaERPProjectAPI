using FluentValidation;

namespace Application.StockItem.Commands.Patch;

public class PatchStockItemCommandValidator : AbstractValidator<PatchStockItemCommand>
{
    public PatchStockItemCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0).WithMessage("Qeyd düzgün seçilməyib.");

        When(x => x.Request.Name is not null, () =>
        {
            RuleFor(x => x.Request.Name)
                .NotEmpty().WithMessage("Ad boş ola bilməz.")
                .MaximumLength(200).WithMessage("Məhsulun adı 200 simvoldan uzun ola bilməz.");
        });

        When(x => x.Request.Barcode is not null, () =>
        {
            RuleFor(x => x.Request.Barcode)
                .MaximumLength(100).WithMessage("Barkod 100 simvoldan uzun ola bilməz.");
        });

        When(x => x.Request.Type.HasValue, () =>
        {
            RuleFor(x => x.Request.Type!.Value)
                .IsInEnum().WithMessage("Məhsulun növü düzgün deyil.");
        });

        When(x => x.Request.Unit.HasValue, () =>
        {
            RuleFor(x => x.Request.Unit!.Value)
                .IsInEnum().WithMessage("Ölçü vahidi düzgün deyil.");
        });

        When(x => x.Request.CategoryId.HasValue, () =>
        {
            RuleFor(x => x.Request.CategoryId!.Value)
                .GreaterThan(0).WithMessage("Kateqoriya seçilməyib.");
        });
    }
}