using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreQuickSlots;

// ---- Quick slots (50 fast-sale buttons per till) -------------------------------------------

public record GetStoreQuickSlotsQuery(int RegisterId) : IRequest<List<StoreQuickSlotResponse>>;
