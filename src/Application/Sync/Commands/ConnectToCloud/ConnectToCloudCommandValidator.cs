using FluentValidation;

namespace Application.Sync.Commands.ConnectToCloud;

public class ConnectToCloudCommandValidator : AbstractValidator<ConnectToCloudCommand>
{
    public ConnectToCloudCommandValidator()
    {
        RuleFor(x => x.Request.CloudUrl).Must(BeSafeAddress).WithMessage("Bulud ünvanı https:// ilə başlamalıdır.");
        RuleFor(x => x.Request.Code).NotEmpty().WithMessage("Qoşulma kodunu daxil edin.");
        RuleFor(x => x.Request.ServerName).NotEmpty().WithMessage("Serverin adını daxil edin.");
    }

    // Plain http only to this very computer (development): the token and the data must not cross a network readable.
    private static bool BeSafeAddress(string url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback));
}
