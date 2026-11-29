using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.CompanyEmail.Commands.DeleteCompanyEmailSettings;

public class DeleteCompanyEmailSettingsCommandHandler : IRequestHandler<DeleteCompanyEmailSettingsCommand>
{
    private readonly ICompanyEmailSettingsRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public DeleteCompanyEmailSettingsCommandHandler(ICompanyEmailSettingsRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task Handle(DeleteCompanyEmailSettingsCommand command, CancellationToken ct)
    {
        if (await _repository.GetByCompanyIdAsync(_currentUser.CompanyId, ct) is { } settings)
        {
            _repository.Remove(settings);
            await _repository.SaveChangesAsync(ct);
        }
    }
}
