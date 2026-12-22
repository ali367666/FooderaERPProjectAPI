using FluentValidation;

namespace Application.MyProfile.Commands.UpdateMyProfile;

public class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    private const string PhonePattern = @"^\s*\+?[0-9 ()\-]{3,29}\s*$";

    public UpdateMyProfileCommandValidator()
    {
        RuleFor(x => x.Request.FullName).NotEmpty().WithMessage("Ad, soyad yazın.").MaximumLength(150);
        RuleFor(x => x.Request.Email).EmailAddress().WithMessage("E-poçt ünvanı düzgün deyil.").MaximumLength(150)
            .When(x => !string.IsNullOrWhiteSpace(x.Request.Email));
        RuleFor(x => x.Request.PhoneNumber).Matches(PhonePattern).WithMessage("Telefon nömrəsi düzgün deyil.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.PhoneNumber));
    }
}
