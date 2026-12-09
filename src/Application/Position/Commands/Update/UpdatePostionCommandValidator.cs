using FluentValidation;

namespace Application.Positions.Commands.Update;

public class UpdatePositionCommandValidator : AbstractValidator<UpdatePositionCommand>
{
    public UpdatePositionCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Qeyd düzgün seçilməyib.");

        // 0 = no department chosen: allowed only for a company without the Departments module (the handler refuses it otherwise).
        RuleFor(x => x.Request.DepartmentId)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Şöbə düzgün seçilməyib.");

        RuleFor(x => x.Request.Name)
            .NotEmpty()
            .WithMessage("Vəzifənin adını daxil edin.")
            .MaximumLength(100)
            .WithMessage("Vəzifənin adı 100 simvoldan uzun ola bilməz.");
    }
}