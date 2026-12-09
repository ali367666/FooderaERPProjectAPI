using Domain.Enums;
using FluentValidation;

namespace Application.Warehouse.Commands.Create;

public class CreateWarehouseCommandValidator : AbstractValidator<CreateWarehouseCommand>
{
    public CreateWarehouseCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("Anbarın adını daxil edin.")
            .MaximumLength(100).WithMessage("Anbarın adı 100 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.CompanyId)
            .GreaterThan(0).WithMessage("Şirkət seçilməyib.");

        RuleFor(x => x.Request.Type)
            .IsInEnum().WithMessage("Anbarın növü düzgün deyil.");

        RuleFor(x => x.Request.RestaurantId)
            .NotNull()
            .When(x => x.Request.Type == WarehouseType.Restaurant)
            .WithMessage("Filial anbarı üçün filial seçin.");

        RuleFor(x => x.Request.DriverUserId)
            .NotNull()
            .When(x => x.Request.Type == WarehouseType.Vehicle)
            .WithMessage("Maşın anbarı üçün sürücü seçin.");

        RuleFor(x => x.Request)
            .Must(request =>
                request.Type switch
                {
                    WarehouseType.HeadOffice =>
                        request.RestaurantId is null && request.DriverUserId is null,

                    WarehouseType.Restaurant =>
                        request.RestaurantId.HasValue && request.DriverUserId is null,

                    WarehouseType.Vehicle =>
                        request.DriverUserId.HasValue && request.RestaurantId is null,

                    _ => false
                })
            .WithMessage("Anbarın növü seçilən bağlantıya uyğun deyil.");
    }
}