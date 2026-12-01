using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreShiftReport;

public class GetStoreShiftReportQueryHandler : StoreCashHandlerBase, IRequestHandler<GetStoreShiftReportQuery, StoreShiftReportResponse>
{
    public GetStoreShiftReportQueryHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser)
        : base(repository, customers, currentUser)
    {
    }

    public Task<StoreShiftReportResponse> Handle(GetStoreShiftReportQuery query, CancellationToken ct)
        => BuildReportAsync(query.ShiftId, ct);
}
