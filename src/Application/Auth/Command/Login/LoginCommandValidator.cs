using FluentValidation;

namespace Application.Auth.Commands.Login;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Request.EmailOrUserName)
            .NotEmpty().WithMessage("İstifadəçi adını daxil edin.")
            .MaximumLength(100);

        RuleFor(x => x.Request.Password)
            .NotEmpty().WithMessage("Parolu daxil edin.");
    }
}