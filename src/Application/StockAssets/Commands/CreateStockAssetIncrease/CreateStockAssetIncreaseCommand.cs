using Application.StockAssets.Dtos.Request;
using Application.Common.Responce;
using MediatR;

namespace Application.StockAssets.Commands.CreateStockAssetIncrease;

public record CreateStockAssetIncreaseCommand(CreateStockAssetIncreaseRequest Request) : IRequest<BaseResponse>;
