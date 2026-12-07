using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.PublicMenu.Dtos;
using Application.PublicMenu.Queries;
using Application.PublicMenu.Services;
using Application.QrMenu.Commands;
using Application.QrMenu.Dtos;
using Application.QrMenu.Queries;
using Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Publishing the QR menu, the QR screen's status and what a guest gets when scanning a code.</summary>
public class QrMenuHandlersTests
{
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IQrMenuRepository _qr = Substitute.For<IQrMenuRepository>();
    private readonly IPublicMenuBuilder _builder = Substitute.For<IPublicMenuBuilder>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    private static List<PublicMenuCategoryResponse> Menu(decimal price = 5m) => new()
    {
        new() { Id = 1, Name = "Food", Items = { new() { Id = 10, Name = "Soup", Price = price, IsAvailable = true } } },
    };

    public QrMenuHandlersTests()
    {
        _user.CompanyId.Returns(1);
        _restaurants.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 5, CompanyId = 1, Name = "Filial" });
        _restaurants.GetByIdAsync(6, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 6, CompanyId = 2, Name = "Foreign" });
        _builder.BuildCategoriesAsync(1, Arg.Any<CancellationToken>(), Arg.Any<int?>()).Returns(_ => Menu());
        _builder.ComputeHash(Arg.Any<IReadOnlyCollection<PublicMenuCategoryResponse>>()).Returns("HASH-LIVE");
        _builder.GetOutOfStockMenuItemIdsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int>());
    }

    private PublishQrMenuCommandHandler Publisher() => new(_restaurants, _qr, _builder, _user, _mediator);
    private GetQrMenuStatusQueryHandler Status() => new(_restaurants, _qr, _builder, _user);
    private GetPublicMenuQueryHandler Public() => new(_restaurants, _settings, _qr, _builder, NullLogger<GetPublicMenuQueryHandler>.Instance);

    // ---- publish ----

    [Fact]
    public async Task Publishing_the_first_time_creates_a_snapshot_of_the_current_menu()
    {
        PublicMenuSnapshot? added = null;
        await _qr.AddSnapshotAsync(Arg.Do<PublicMenuSnapshot>(s => added = s), Arg.Any<CancellationToken>());
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);

        await Publisher().Handle(new PublishQrMenuCommand(5), default);

        Assert.Equal((1, 5, "HASH-LIVE"), (added!.CompanyId, added.RestaurantId, added.ContentHash));
        Assert.Equal("Soup", JsonSerializer.Deserialize<List<PublicMenuCategoryResponse>>(added.MenuJson)![0].Items[0].Name);
        Assert.True(added.PublishedAtUtc > DateTime.UtcNow.AddMinutes(-1));
        await _qr.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _mediator.Received(1).Send(Arg.Is<GetQrMenuStatusQuery>(q => q.RestaurantId == 5), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Publishing_again_updates_the_same_snapshot()
    {
        var existing = new PublicMenuSnapshot { CompanyId = 1, RestaurantId = 5, MenuJson = "[]", ContentHash = "OLD" };
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns(existing);

        await Publisher().Handle(new PublishQrMenuCommand(5), default);

        Assert.Equal("HASH-LIVE", existing.ContentHash);
        Assert.NotEqual("[]", existing.MenuJson);
        await _qr.DidNotReceive().AddSnapshotAsync(Arg.Any<PublicMenuSnapshot>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_or_foreign_branch_cannot_be_published_or_shown()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Publisher().Handle(new PublishQrMenuCommand(99), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Publisher().Handle(new PublishQrMenuCommand(6), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Status().Handle(new GetQrMenuStatusQuery(6), default));

        await _qr.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- status ----

    [Fact]
    public async Task Tables_without_a_token_get_one_and_the_status_lists_their_menu_paths_and_views()
    {
        var withToken = new RestaurantTable { Id = 1, Name = "T1", QrToken = "abc" };
        var without = new RestaurantTable { Id = 2, Name = "T2" };
        _qr.GetQrTablesAsync(1, 5, Arg.Any<CancellationToken>()).Returns(new List<RestaurantTable> { withToken, without });
        _qr.CountScansByTableAsync(5, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int> { [1] = 12 });
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);

        var r = await Status().Handle(new GetQrMenuStatusQuery(5), default);

        Assert.False(string.IsNullOrEmpty(without.QrToken));
        Assert.Equal("abc", withToken.QrToken);
        Assert.Equal(("/menu/5?t=abc", 12), (r.Tables[0].MenuPath, r.Tables[0].ViewsThisMonth));
        Assert.Equal(($"/menu/5?t={without.QrToken}", 0), (r.Tables[1].MenuPath, r.Tables[1].ViewsThisMonth));
        await _qr.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Existing_tokens_are_not_rewritten_and_nothing_is_saved()
    {
        _qr.GetQrTablesAsync(1, 5, Arg.Any<CancellationToken>()).Returns(new List<RestaurantTable> { new() { Id = 1, Name = "T1", QrToken = "abc" } });
        _qr.CountScansByTableAsync(5, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int>());

        await Status().Handle(new GetQrMenuStatusQuery(5), default);

        await _qr.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pending_changes_show_when_never_published_or_the_hash_differs()
    {
        _qr.GetQrTablesAsync(1, 5, Arg.Any<CancellationToken>()).Returns(new List<RestaurantTable>());
        _qr.CountScansByTableAsync(5, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int>());

        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);
        var never = await Status().Handle(new GetQrMenuStatusQuery(5), default);
        Assert.True(never.HasPendingChanges);
        Assert.Null(never.PublishedAtUtc);

        var published = DateTime.UtcNow.AddDays(-1);
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns(new PublicMenuSnapshot { ContentHash = "OLD", PublishedAtUtc = published });
        Assert.True((await Status().Handle(new GetQrMenuStatusQuery(5), default)).HasPendingChanges);

        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns(new PublicMenuSnapshot { ContentHash = "HASH-LIVE", PublishedAtUtc = published });
        var current = await Status().Handle(new GetQrMenuStatusQuery(5), default);
        Assert.False(current.HasPendingChanges);
        Assert.Equal(published, current.PublishedAtUtc);
    }

    // ---- public menu ----

    [Fact]
    public async Task An_unknown_branch_has_no_public_menu_and_no_scan_is_counted()
    {
        Assert.Null(await Public().Handle(new GetPublicMenuQuery(99), default));

        await _qr.DidNotReceive().AddScanAsync(Arg.Any<QrMenuScan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_branch_that_never_published_shows_the_live_menu_with_its_settings()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = 1, Slogan = "Yummy", ProductColor = "#fff", ContactPhoneNumber = "055" });

        var r = (await Public().Handle(new GetPublicMenuQuery(5), default))!;

        Assert.Equal(("Filial", "Yummy", "#fff", "055"), (r.RestaurantName, r.Slogan, r.ProductColor, r.ContactPhoneNumber));
        Assert.Equal("Soup", r.Categories[0].Items[0].Name);
    }

    [Fact]
    public async Task A_published_menu_is_shown_as_published_and_not_the_live_prices()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns(new PublicMenuSnapshot { MenuJson = JsonSerializer.Serialize(Menu(price: 3m)) });
        _builder.BuildCategoriesAsync(1, Arg.Any<CancellationToken>(), Arg.Any<int?>()).Returns(_ => Menu(price: 9m));

        var r = (await Public().Handle(new GetPublicMenuQuery(5), default))!;

        Assert.Equal(3m, r.Categories[0].Items[0].Price);
        await _builder.DidNotReceive().BuildCategoriesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>(), Arg.Any<int?>());
    }

    [Fact]
    public async Task Availability_is_always_read_live_even_on_a_published_menu()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns(new PublicMenuSnapshot { MenuJson = JsonSerializer.Serialize(Menu()) });
        _builder.GetOutOfStockMenuItemIdsAsync(1, 5, Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 10 });

        var r = (await Public().Handle(new GetPublicMenuQuery(5), default))!;

        Assert.False(r.Categories[0].Items[0].IsAvailable);
    }

    [Fact]
    public async Task A_table_token_names_the_table_and_the_scan_is_recorded_for_it()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);
        _qr.FindTableByTokenAsync(5, "abc", Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 3, Name = "T3", QrToken = "abc" });

        var r = (await Public().Handle(new GetPublicMenuQuery(5, " abc "), default))!;

        Assert.Equal(("T3", "abc"), (r.TableName, r.TableToken));
        await _qr.Received(1).AddScanAsync(Arg.Is<QrMenuScan>(s => s.RestaurantId == 5 && s.TableId == 3), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_or_missing_token_shows_the_plain_menu_and_still_counts_the_scan()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);
        _qr.FindTableByTokenAsync(5, "nope", Arg.Any<CancellationToken>()).Returns((RestaurantTable?)null);

        var unknown = (await Public().Handle(new GetPublicMenuQuery(5, "nope"), default))!;
        var none = (await Public().Handle(new GetPublicMenuQuery(5), default))!;

        Assert.Null(unknown.TableName);
        Assert.Null(none.TableName);
        await _qr.Received(2).AddScanAsync(Arg.Is<QrMenuScan>(s => s.TableId == null), Arg.Any<CancellationToken>());
        await _qr.DidNotReceive().FindTableByTokenAsync(5, "", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failing_scan_counter_never_stops_the_guest_from_seeing_the_menu()
    {
        _qr.GetSnapshotAsync(5, Arg.Any<CancellationToken>()).Returns((PublicMenuSnapshot?)null);
        _qr.AddScanAsync(Arg.Any<QrMenuScan>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("db down"));

        var r = await Public().Handle(new GetPublicMenuQuery(5), default);

        Assert.NotNull(r);
    }
}
