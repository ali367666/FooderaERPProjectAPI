using Application.StoreMode.Trade.Dtos.Request;
using Application.Common.Exceptions;

namespace Application.StoreMode.Trade;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StorePaymentReversalHandlerBase
{
    protected static string RequireReason(ReverseStorePaymentRequest request)
        => string.IsNullOrWhiteSpace(request.Reason) ? throw new BadRequestException("Ləğv səbəbini yazın.") : request.Reason.Trim();
}
