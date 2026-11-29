using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.SaveStoreCategory;

public record SaveStoreCategoryCommand(int? Id, SaveStoreCategoryRequest Request) : IRequest<StoreCategoryResponse>;
