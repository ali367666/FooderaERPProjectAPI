using Application.StockWriteOffs.Dtos.Response;
using MediatR;

namespace Application.StockWriteOffs.Queries.GetStockWriteOffs;

/// <param name="From">First day (inclusive); null = no lower bound.</param>
/// <param name="To">Last day (inclusive); null = no upper bound.</param>
public record GetStockWriteOffsQuery(DateTime? From, DateTime? To, int? WarehouseId) : IRequest<StockWriteOffListResponse>;
