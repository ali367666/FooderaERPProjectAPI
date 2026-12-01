using Application.StoreMode.Pricing.Dtos.Request;
using Application.StoreMode.Pricing.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Pricing.Commands.SaveStoreBranchPrices;

public record SaveStoreBranchPricesCommand(int ProductId, SaveStoreBranchPricesRequest Request) : IRequest<List<StoreBranchPriceItem>>;
