using Application.WarehouseStock.Commands.UpdateDocument;
using FluentValidation;

namespace Application.WarehouseStock.Validators;

public class UpdateWarehouseStockDocumentCommandValidator : AbstractValidator<UpdateWarehouseStockDocumentCommand>
{
    public UpdateWarehouseStockDocumentCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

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
