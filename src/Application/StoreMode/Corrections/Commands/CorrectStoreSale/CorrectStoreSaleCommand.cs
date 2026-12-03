using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Corrections.Commands.CorrectStoreSale;

public record CorrectStoreSaleCommand(int Id, CorrectStoreSaleRequest Request) : IRequest<StoreSaleResponse>;
