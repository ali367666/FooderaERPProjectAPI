namespace Application.Common.Interfaces.Abstracts.Services;

public interface IRestaurantFiscalService
{
    /// <summary>
    /// Sends the order's fiscal payments that were not sent yet and records the answer; with <c>retry</c> also
    /// those that were tried and did not get through. Never throws; null when there was nothing to send.
    /// </summary>
    Task<Application.Fiscal.Models.FiscalResult?> RegisterOrderAsync(int orderId, CancellationToken ct, bool retry = false);
}
