using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreCashOrders;

/// <summary>
/// Cash orders (kassa orderləri), the documents of money in and out: a receipt order (mədaxil) is a payment taken from a customer, a payment order
/// (məxaric) is a payment made to a supplier. They are read from the customer and supplier payments, so a payment taken at the till shows up here too.
/// </summary>
public record GetStoreCashOrdersQuery(
    string? Kind, DateTime? From, DateTime? To, int? RegisterId, int? PartyId, string? Code, bool IncludeReversed = true)
    : IRequest<StoreCashOrderListResponse>;
