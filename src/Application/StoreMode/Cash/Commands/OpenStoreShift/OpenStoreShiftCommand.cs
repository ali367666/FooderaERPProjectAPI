using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.OpenStoreShift;

public record OpenStoreShiftCommand(OpenStoreShiftRequest Request) : IRequest<StoreShiftResponse>;
