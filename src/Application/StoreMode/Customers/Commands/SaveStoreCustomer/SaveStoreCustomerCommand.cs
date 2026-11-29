using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Commands.SaveStoreCustomer;

public record SaveStoreCustomerCommand(int? Id, SaveStoreCustomerRequest Request) : IRequest<StoreCustomerResponse>;
