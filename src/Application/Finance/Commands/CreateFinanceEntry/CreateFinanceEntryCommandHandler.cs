using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Finance.Dtos;
using Domain.Entities;
using MediatR;

namespace Application.Finance.Commands.CreateFinanceEntry;

public class CreateFinanceEntryCommandHandler : IRequestHandler<CreateFinanceEntryCommand, FinanceEntryResponse>
{
    private readonly IFinanceRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public CreateFinanceEntryCommandHandler(IFinanceRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<FinanceEntryResponse> Handle(CreateFinanceEntryCommand command, CancellationToken cancellationToken)
    {
        FinanceEntryMapper.Validate(command.Request);

        var entry = new FinanceEntry
        {
            CompanyId = _currentUserService.CompanyId,
            CreatedByUserId = _currentUserService.UserId,
            CreatedAtUtc = DateTime.UtcNow,
        };
        FinanceEntryMapper.Apply(entry, command.Request);

        await _repository.AddAsync(entry, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);
        return FinanceEntryMapper.Map(entry);
    }
}
