using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Finance.Dtos;
using MediatR;

namespace Application.Finance.Commands.UpdateFinanceEntry;

public class UpdateFinanceEntryCommandHandler : IRequestHandler<UpdateFinanceEntryCommand, FinanceEntryResponse>
{
    private readonly IFinanceRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public UpdateFinanceEntryCommandHandler(IFinanceRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<FinanceEntryResponse> Handle(UpdateFinanceEntryCommand command, CancellationToken cancellationToken)
    {
        FinanceEntryMapper.Validate(command.Request);

        var entry = await _repository.GetByIdAsync(_currentUserService.CompanyId, command.Id, cancellationToken)
            ?? throw new NotFoundException("Qeyd tapılmadı.");

        FinanceEntryMapper.Apply(entry, command.Request);
        entry.LastModifiedByUserId = _currentUserService.UserId;
        entry.LastModifiedAtUtc = DateTime.UtcNow;

        await _repository.SaveChangesAsync(cancellationToken);
        return FinanceEntryMapper.Map(entry);
    }
}
