using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Stock.Commands.AdjustStoreStock;

public record AdjustStoreStockCommand(AdjustStoreStockRequest Request) : IRequest<StoreStockBalanceResponse>;
