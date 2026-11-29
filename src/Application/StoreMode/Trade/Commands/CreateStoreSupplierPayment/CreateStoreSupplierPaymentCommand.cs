using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.CreateStoreSupplierPayment;

public record CreateStoreSupplierPaymentCommand(CreateStoreSupplierPaymentRequest Request) : IRequest<StoreSupplierPaymentResponse>;
