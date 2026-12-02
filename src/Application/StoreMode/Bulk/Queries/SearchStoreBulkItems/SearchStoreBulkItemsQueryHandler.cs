using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Models;
using MediatR;

namespace Application.StoreMode.Bulk.Queries.SearchStoreBulkItems;

public class SearchStoreBulkItemsQueryHandler : IRequestHandler<SearchStoreBulkItemsQuery, List<StoreBulkRecord>>
{
    private readonly IStoreBulkRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public SearchStoreBulkItemsQueryHandler(IStoreBulkRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<StoreBulkRecord>> Handle(SearchStoreBulkItemsQuery query, CancellationToken ct)
    {
        var request = query.Request;
        if (request.Types.Count == 0)
            throw new BadRequestException("Ən azı bir soraqça və ya sənəd növü seçin.");

        // The days are the business's own days.
        DateTime? from = request.From is { } first ? BusinessTime.ToUtc(first.Date) : null;
        DateTime? to = request.To is { } last ? BusinessTime.ToUtc(last.Date.AddDays(1)) : null;

        var found = new List<StoreBulkRecord>();
        foreach (var type in request.Types.Distinct().Where(Enum.IsDefined))
        {
            found.AddRange(await _repository.SearchAsync(
                _currentUser.CompanyId, type, from, to,
                string.IsNullOrWhiteSpace(request.Search) ? null : request.Search, _currentUser.UserId, ct));
        }

        return request.MarkedOnly ? found.Where(x => x.IsMarked).ToList() : found;
    }
}
