using FluentValidation;

namespace Application.Sync.Commands.PairServer;

public class PairServerCommandValidator : AbstractValidator<PairServerCommand>
{
    public PairServerCommandValidator()
    {
        RuleFor(x => x.Request.Code).NotEmpty().WithMessage("Qoşulma kodunu daxil edin.");
        RuleFor(x => x.Request.ServerName).NotEmpty().WithMessage("Serverin adını daxil edin.");
    }
}
