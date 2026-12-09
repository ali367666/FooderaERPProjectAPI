using FluentValidation;

namespace Application.Positions.Commands.Delete;

public class DeletePositionCommandValidator : AbstractValidator<DeletePositionCommand>
{
    public DeletePositionCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Qeyd düzgün seçilməyib.");
    }
}