using Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Application.Notifications;

/// <summary>
/// Tells the people behind a stock document (or the people who can act on it) what happened to it.
/// Whoever did it is not told, except about low stock, and a failed notification never fails the operation.
/// </summary>
public class StockNotifier
{
    private const int MaxRecipients = 30;

    private readonly IIdentityAdminService _identity;
    private readonly INotificationService _notifications;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<StockNotifier> _logger;

    public StockNotifier(
        IIdentityAdminService identity,
        INotificationService notifications,
        ICurrentUserService currentUser,
        ILogger<StockNotifier> logger)
    {
        _identity = identity;
        _notifications = notifications;
        _currentUser = currentUser;
        _logger = logger;
    }

    public Task NotifyUserAsync(
        int? userId, int companyId, string title, string message, string type, int referenceId, CancellationToken ct) =>
        SendAsync(
            () => Task.FromResult(userId is > 0 ? new List<int> { userId.Value } : new List<int>()),
            companyId, title, message, type, referenceId, ct);

    public Task NotifyHoldersAsync(
        string permission, int companyId, string title, string message, string type, int referenceId, CancellationToken ct) =>
        SendAsync(
            () => _identity.GetUserIdsWithPermissionAsync(companyId, permission, ct),
            companyId, title, message, type, referenceId, ct);

    /// <summary>A level alert is about the goods, so whoever used them is told as well.</summary>
    public Task NotifyLowStockAsync(
        string permission, int companyId, string title, string message, int stockItemId, CancellationToken ct) =>
        SendAsync(
            () => _identity.GetUserIdsWithPermissionAsync(companyId, permission, ct),
            companyId, title, message, "LowStock", stockItemId, ct, "StockItem", includeActor: true);

    private async Task SendAsync(
        Func<Task<List<int>>> recipients,
        int companyId, string title, string message, string type, int referenceId, CancellationToken ct,
        string? referenceType = null, bool includeActor = false)
    {
        try
        {
            var actor = _currentUser.UserId;
            foreach (var userId in (await recipients()).Where(x => includeActor || x != actor).Take(MaxRecipients))
                await _notifications.CreateAsync(
                    userId, companyId, title, message, type, referenceId, referenceType ?? type,
                    actor > 0 ? actor : null, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Stock notification failed: {Title}", title);
        }
    }
}
