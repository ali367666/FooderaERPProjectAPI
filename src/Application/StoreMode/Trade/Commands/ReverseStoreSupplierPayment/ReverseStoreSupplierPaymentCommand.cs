using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Dtos.Request;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ReverseStoreSupplierPayment;

/// <summary>Cancels a payment made to a supplier by a counter entry; the purchases it paid become unpaid again.</summary>
public record ReverseStoreSupplierPaymentCommand(int PaymentId, ReverseStorePaymentRequest Request) : IRequest<StoreSupplierPaymentResponse>;
