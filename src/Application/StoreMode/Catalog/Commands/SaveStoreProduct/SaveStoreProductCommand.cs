using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.SaveStoreProduct;

public record SaveStoreProductCommand(int? Id, SaveStoreProductRequest Request) : IRequest<StoreProductResponse>;
