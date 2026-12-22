using FluentValidation;

namespace Application.MyProfile.Commands.ChangeMyPassword;

public class ChangeMyPasswordCommandValidator : AbstractValidator<ChangeMyPasswordCommand>
{
    public ChangeMyPasswordCommandValidator()
    {
        RuleFor(x => x.Request.CurrentPassword).NotEmpty().WithMessage("Hazırkı parolu yazın.");
        RuleFor(x => x.Request.NewPassword)
            .NotEmpty().WithMessage("Yeni parolu yazın.")
            .MaximumLength(100)
            .NotEqual(x => x.Request.CurrentPassword).WithMessage("Yeni parol köhnəsi ilə eyni olmamalıdır.");
    }
}
