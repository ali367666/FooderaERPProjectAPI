using FluentValidation;

namespace Application.PlatformContacts.Commands.SavePlatformContact;

public class SavePlatformContactCommandValidator : AbstractValidator<SavePlatformContactCommand>
{
    private const string PhonePattern = @"^\s*\+?[0-9 ()\-]{3,29}\s*$";

    public SavePlatformContactCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().WithMessage("Ad yazın.").MaximumLength(150);
        RuleFor(x => x.Request.Phone).Matches(PhonePattern).WithMessage("Telefon nömrəsi düzgün deyil.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.Phone));
        RuleFor(x => x.Request.SecondPhone).Matches(PhonePattern).WithMessage("İkinci telefon nömrəsi düzgün deyil.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.SecondPhone));
        RuleFor(x => x.Request.WhatsApp).Matches(PhonePattern).WithMessage("WhatsApp nömrəsi düzgün deyil.")
            .When(x => !string.IsNullOrWhiteSpace(x.Request.WhatsApp));
        RuleFor(x => x.Request.Email).EmailAddress().WithMessage("E-poçt ünvanı düzgün deyil.").MaximumLength(150)
            .When(x => !string.IsNullOrWhiteSpace(x.Request.Email));
        RuleFor(x => x.Request.Website).Must(BeWebAddress).WithMessage("Sayt ünvanı http:// və ya https:// ilə başlamalıdır.").MaximumLength(300);
        RuleFor(x => x.Request.LogoUrl).Must(BeWebAddress).WithMessage("Loqo ünvanı düzgün deyil.").MaximumLength(500);
        RuleFor(x => x.Request.Address).MaximumLength(300);
        RuleFor(x => x.Request.WorkHours).MaximumLength(150);
    }

    // Only web links: these are shown as clickable addresses to every company.
    private static bool BeWebAddress(string? value) =>
        string.IsNullOrWhiteSpace(value)
        || (Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
}
