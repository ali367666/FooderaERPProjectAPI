using Application.WarehouseStock.Commands.CreateDocument;
using FluentValidation;

namespace Application.WarehouseStock.Validators;

public class CreateWarehouseStockDocumentCommandValidator : AbstractValidator<CreateWarehouseStockDocumentCommand>
{
    public CreateWarehouseStockDocumentCommandValidator()
    {
        RuleFor(x => x.Request.WarehouseId)
            .GreaterThan(0)
            .WithMessage("Anbarı seçin.");

        RuleFor(x => x.Request.Lines)
            .NotEmpty()
            .WithMessage("Ən azı bir sətir əlavə edin.");

        RuleForEach(x => x.Request.Lines)
            .ChildRules(line =>
            {
                line.RuleFor(l => l.StockItemId).GreaterThan(0).WithMessage("Stok məhsulunu seçin.");
                line.RuleFor(l => l.Quantity).GreaterThan(0).WithMessage("Miqdar 0-dan böyük olmalıdır.");
                line.RuleFor(l => l.UnitId).GreaterThan(0).WithMessage("Ölçü vahidini seçin.");
            });
    }
}
