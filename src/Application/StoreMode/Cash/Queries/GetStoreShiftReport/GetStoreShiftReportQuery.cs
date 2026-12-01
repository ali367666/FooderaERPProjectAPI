using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreShiftReport;

public record GetStoreShiftReportQuery(int ShiftId) : IRequest<StoreShiftReportResponse>;
