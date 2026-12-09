using FluentValidation;

namespace Application.Positions.Commands.Create;

public class CreatePositionCommandValidator : AbstractValidator<CreatePositionCommand>
{
    public CreatePositionCommandValidator()
    {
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