using Application.StockWriteOffs.Dtos.Request;
using Application.Common.Responce;
using MediatR;

namespace Application.StockWriteOffs.Commands.CreateStockWriteOff;

public record CreateStockWriteOffCommand(CreateStockWriteOffRequest Request) : IRequest<BaseResponse>;
