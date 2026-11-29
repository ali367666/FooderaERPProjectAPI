using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Commands.SaveStoreQuickSlot;

public record SaveStoreQuickSlotCommand(int RegisterId, SaveStoreQuickSlotRequest Request) : IRequest<List<StoreQuickSlotResponse>>;
