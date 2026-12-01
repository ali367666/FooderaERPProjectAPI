using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.ReopenStoreShift;

/// <summary>Opens a closed shift again (needs its own permission and a reason). The Z figures are cleared and are worked out again at the next closing.</summary>
public record ReopenStoreShiftCommand(int ShiftId, ReopenStoreShiftRequest Request) : IRequest<StoreShiftResponse>;
