using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.SaveStoreSupplier;

public record SaveStoreSupplierCommand(int? Id, SaveStoreSupplierRequest Request) : IRequest<StoreSupplierResponse>;
