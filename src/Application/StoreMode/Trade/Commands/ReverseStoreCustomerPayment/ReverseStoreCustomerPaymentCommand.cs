using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Dtos.Request;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ReverseStoreCustomerPayment;

/// <summary>Cancels a customer's debt payment by a counter entry (the payment itself stays, marked reversed). Only while its shift is open.</summary>
public record ReverseStoreCustomerPaymentCommand(int PaymentId, ReverseStorePaymentRequest Request) : IRequest<StoreCustomerStatementResponse>;
