using Application.StoreMode.Sync.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Sync.Queries.PullStoreSync;

/// <summary>What a till keeps for offline work: active products with prices, barcodes and the warehouse's stock, plus the rules.</summary>
public record PullStoreSyncQuery(int? WarehouseId) : IRequest<StoreSyncPullResponse>;
