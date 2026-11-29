using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.CompanyEmail.Commands.SendTestEmail;

public class SendTestEmailCommandHandler : IRequestHandler<SendTestEmailCommand>
{
    private readonly ICompanyEmailService _mail;
    private readonly ICurrentUserService _currentUser;

    public SendTestEmailCommandHandler(ICompanyEmailService mail, ICurrentUserService currentUser)
    {
        _mail = mail;
        _currentUser = currentUser;
    }

    public Task Handle(SendTestEmailCommand command, CancellationToken ct)
        => _mail.SendTestAsync(_currentUser.CompanyId, EmailAddressRule.Require(command.Request.To), ct);
}
