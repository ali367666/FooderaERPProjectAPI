using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Bulk.Commands.MarkStoreBulkItems;

public class MarkStoreBulkItemsCommandHandler
    : IRequestHandler<MarkStoreBulkItemsCommand, List<StoreBulkResultResponse>>
{
    private readonly IStoreBulkRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public MarkStoreBulkItemsCommandHandler(IStoreBulkRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<StoreBulkResultResponse>> Handle(MarkStoreBulkItemsCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var records = await StoreBulkSelection.LoadAsync(
            _repository, companyId, command.Request.Items, _currentUser.UserId, ct);

        await _repository.SetMarksAsync(
            companyId,
            records.Select(r => new StoreBulkKey { Type = r.Type, Id = r.Id }).ToList(),
            command.Request.Mark, _currentUser.UserId, ct);

        return records.Select(r => new StoreBulkResultResponse
        {
            Type = r.Type,
            Id = r.Id,
            Title = r.Title,
            Success = true,
            // Marking is allowed for anything; the person is told at once what could not be deleted later.
            Message = command.Request.Mark ? r.BlockReason : null
        }).ToList();
    }
}
