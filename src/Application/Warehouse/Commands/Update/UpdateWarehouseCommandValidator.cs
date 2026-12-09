using Domain.Enums;
using FluentValidation;

namespace Application.Warehouse.Commands.Update;

public class UpdateWarehouseCommandValidator : AbstractValidator<UpdateWarehouseCommand>
{
    public UpdateWarehouseCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Anbar seçilməyib.");

        RuleFor(x => x.Request.Name)
            .NotEmpty()
            .WithMessage("Anbarın adını daxil edin.")
            .MaximumLength(100)
            .WithMessage("Anbarın adı 100 simvoldan uzun ola bilməz.");

        RuleFor(x => x.Request.CompanyId)
            .GreaterThan(0)
            .WithMessage("Şirkət seçilməyib.");

        RuleFor(x => x.Request.Type)
            .IsInEnum()
            .WithMessage("Anbarın növü düzgün deyil.");

        RuleFor(x => x.Request)
            .Must(x => !(x.Type == WarehouseType.Restaurant && x.RestaurantId is null))
            .WithMessage("Filial anbarı üçün filial seçin.");

        RuleFor(x => x.Request)
            .Must(x => !(x.Type == WarehouseType.Vehicle && x.DriverUserId is null))
            .WithMessage("Maşın anbarı üçün sürücü seçin.");

        RuleFor(x => x.Request)
            .Must(x => !(x.Type == WarehouseType.HeadOffice && (x.RestaurantId.HasValue || x.DriverUserId.HasValue)))
            .WithMessage("Əsas anbara filial və ya sürücü bağlanmır.");

        RuleFor(x => x.Request)
            .Must(x => !(x.Type == WarehouseType.Restaurant && x.DriverUserId.HasValue))
            .WithMessage("Filial anbarına sürücü bağlanmır.");

        RuleFor(x => x.Request)
            .Must(x => !(x.Type == WarehouseType.Vehicle && x.RestaurantId.HasValue))
            .WithMessage("Maşın anbarına filial bağlanmır.");
    }
}