using FluentValidation;

namespace Application.RestaurantTables.Commands.CreateBulk;

public class CreateRestaurantTablesBulkCommandValidator : AbstractValidator<CreateRestaurantTablesBulkCommand>
{
    public CreateRestaurantTablesBulkCommandValidator()
    {
        RuleFor(x => x.Request.RestaurantId)
            .GreaterThan(0).WithMessage("RestaurantId 0-dan böyük olmalıdır.");

        RuleFor(x => x.Request.Count)
            .InclusiveBetween(1, TableBulkPlanner.MaxCount)
            .WithMessage($"Masa sayı 1 ilə {TableBulkPlanner.MaxCount} arasında olmalıdır.");

        RuleFor(x => x.Request.Prefix)
            .MaximumLength(80).WithMessage("Masa adının sözü 80 simvoldan çox ola bilməz.");

        RuleFor(x => x.Request.StartNumber)
            .InclusiveBetween(1, 100000).WithMessage("Başlanğıc nömrə 1 ilə 100000 arasında olmalıdır.")
            .When(x => x.Request.StartNumber.HasValue);

        RuleFor(x => x.Request.Capacity)
            .GreaterThanOrEqualTo(0).WithMessage("Tutum mənfi ola bilməz.");
    }
}
