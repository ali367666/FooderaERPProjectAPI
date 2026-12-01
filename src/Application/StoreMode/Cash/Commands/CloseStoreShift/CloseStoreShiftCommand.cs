using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CloseStoreShift;

public record CloseStoreShiftCommand(int ShiftId, CloseStoreShiftRequest Request) : IRequest<StoreShiftReportResponse>;
