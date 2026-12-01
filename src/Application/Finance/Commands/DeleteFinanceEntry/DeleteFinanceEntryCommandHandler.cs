using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Finance.Commands.DeleteFinanceEntry;

public class DeleteFinanceEntryCommandHandler : IRequestHandler<DeleteFinanceEntryCommand>
{
    private readonly IFinanceRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public DeleteFinanceEntryCommandHandler(IFinanceRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task Handle(DeleteFinanceEntryCommand command, CancellationToken cancellationToken)
    {
        var entry = await _repository.GetByIdAsync(_currentUserService.CompanyId, command.Id, cancellationToken)
            ?? throw new NotFoundException("Qeyd tapılmadı.");

        _repository.Remove(entry);
        await _repository.SaveChangesAsync(cancellationToken);
    }
}
