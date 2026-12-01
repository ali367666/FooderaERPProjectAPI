using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.AddStoreCashMovement;

public record AddStoreCashMovementCommand(int ShiftId, StoreCashMovementRequest Request) : IRequest<StoreShiftReportResponse>;
