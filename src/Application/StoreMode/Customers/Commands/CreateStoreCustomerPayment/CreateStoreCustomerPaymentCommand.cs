using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Customers.Commands.CreateStoreCustomerPayment;

public record CreateStoreCustomerPaymentCommand(CreateStoreCustomerPaymentRequest Request) : IRequest<StoreCustomerStatementResponse>;
