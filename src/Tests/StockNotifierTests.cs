using Application.Common.Interfaces;
using Application.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Who is told about a stock document, and that a failed notification never fails the operation.</summary>
public class StockNotifierTests
{
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly INotificationService _notifications = Substitute.For<INotificationService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StockNotifier _notifier;

    public StockNotifierTests()
    {
        _user.UserId.Returns(5);
        _notifier = new StockNotifier(_identity, _notifications, _user, NullLogger<StockNotifier>.Instance);
    }

    private IEnumerable<int> Told() => _notifications.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(INotificationService.CreateAsync))
        .Select(c => (int)c.GetArguments()[0]!);

    [Fact]
    public async Task One_person_is_told_with_the_reference_and_the_actor()
    {
        await _notifier.NotifyUserAsync(9, 1, "T", "M", "Transfer", 42, default);

        await _notifications.Received(1).CreateAsync(9, 1, "T", "M", "Transfer", 42, "Transfer", 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_person_who_did_it_is_not_told_and_a_missing_user_is_ignored()
    {
        await _notifier.NotifyUserAsync(5, 1, "T", "M", "Transfer", 1, default);
        await _notifier.NotifyUserAsync(null, 1, "T", "M", "Transfer", 1, default);
        await _notifier.NotifyUserAsync(0, 1, "T", "M", "Transfer", 1, default);

        Assert.Empty(Told());
    }

    [Fact]
    public async Task Holders_of_a_permission_are_told_except_the_actor_and_at_most_thirty()
    {
        _identity.GetUserIdsWithPermissionAsync(1, "P", Arg.Any<CancellationToken>()).Returns(Enumerable.Range(1, 60).ToList());

        await _notifier.NotifyHoldersAsync("P", 1, "T", "M", "Transfer", 3, default);

        var told = Told().ToList();
        Assert.Equal(30, told.Count);
        Assert.DoesNotContain(5, told);
    }

    [Fact]
    public async Task A_low_stock_alert_also_reaches_the_actor_and_points_at_the_stock_item()
    {
        _identity.GetUserIdsWithPermissionAsync(1, "P", Arg.Any<CancellationToken>()).Returns(new List<int> { 5, 6 });

        await _notifier.NotifyLowStockAsync("P", 1, "Low", "M", 77, default);

        Assert.Equal(new[] { 5, 6 }, Told().OrderBy(x => x));
        await _notifications.Received(1).CreateAsync(5, 1, "Low", "M", "LowStock", 77, "StockItem", 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_notification_service_or_lookup_never_throws()
    {
        _notifications.CreateAsync(default, default, default!, default!, default!, default, default, default, default)
            .ReturnsForAnyArgs<Task>(_ => throw new Exception("down"));
        await _notifier.NotifyUserAsync(9, 1, "T", "M", "Transfer", 1, default);

        _identity.GetUserIdsWithPermissionAsync(1, "P", Arg.Any<CancellationToken>()).Returns<List<int>>(_ => throw new Exception("identity down"));
        await _notifier.NotifyHoldersAsync("P", 1, "T", "M", "Transfer", 1, default);
    }

    [Fact]
    public async Task Without_a_signed_in_actor_the_notification_has_no_creator()
    {
        _user.UserId.Returns(0);

        await _notifier.NotifyUserAsync(9, 1, "T", "M", "Transfer", 1, default);

        await _notifications.Received(1).CreateAsync(9, 1, "T", "M", "Transfer", 1, "Transfer", null, Arg.Any<CancellationToken>());
    }
}
