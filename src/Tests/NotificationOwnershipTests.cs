using Application.Common.Interfaces;
using Application.Notifications.Commands.Delete;
using Application.Notifications.Commands.MarkRead;
using Application.Notifications.Commands.MarkUnread;
using Application.Notifications.Queries.GetNotificationById;
using Application.Notifications.Queries.GetNotifications;
using Application.Notifications.Queries.GetUnreadCount;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>A person sees and changes only their own notifications (real repository on EF InMemory).</summary>
public class NotificationOwnershipTests
{
    private const int Me = 7;

    private readonly AppDbContext _db;
    private readonly NotificationRepository _repo;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public NotificationOwnershipTests()
    {
        _db = new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _repo = new NotificationRepository(_db);
        _user.UserId.Returns(Me);

        _db.Notifications.AddRange(
            N(1, Me, 1, read: false), N(2, Me, 1, read: true), N(3, Me, 2, read: false),
            N(4, 8, 1, read: false));                       // somebody else's
        _db.SaveChanges();
    }

    private static Notification N(int id, int user, int company, bool read) => new()
    {
        Id = id, UserId = user, CompanyId = company, Title = $"t{id}", Message = "m", Type = "Info", IsRead = read,
    };

    // ---- reading ----

    [Fact]
    public async Task The_list_holds_only_my_notifications_newest_first_and_can_be_limited_to_one_company()
    {
        var all = await new GetNotificationsQueryHandler(_repo, _user).Handle(new GetNotificationsQuery(null), default);
        Assert.Equal(new[] { 3, 2, 1 }, all.Data!.Select(x => x.Id));

        var one = await new GetNotificationsQueryHandler(_repo, _user).Handle(new GetNotificationsQuery(1), default);
        Assert.Equal(new[] { 2, 1 }, one.Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task The_unread_count_is_mine_only_for_all_companies_or_one()
    {
        var handler = new GetUnreadNotificationCountQueryHandler(_repo, _user);

        Assert.Equal(2, (await handler.Handle(new GetUnreadNotificationCountQuery(null), default)).Data);
        Assert.Equal(1, (await handler.Handle(new GetUnreadNotificationCountQuery(1), default)).Data);
        Assert.Equal(0, (await handler.Handle(new GetUnreadNotificationCountQuery(99), default)).Data);
    }

    [Fact]
    public async Task One_notification_is_found_only_for_its_owner_and_company()
    {
        var handler = new GetNotificationByIdQueryHandler(_repo, _user);

        Assert.True((await handler.Handle(new GetNotificationByIdQuery(1, null), default)).Success);
        Assert.True((await handler.Handle(new GetNotificationByIdQuery(1, 1), default)).Success);
        Assert.False((await handler.Handle(new GetNotificationByIdQuery(1, 2), default)).Success);     // wrong company
        Assert.False((await handler.Handle(new GetNotificationByIdQuery(4, null), default)).Success);  // someone else's
        Assert.False((await handler.Handle(new GetNotificationByIdQuery(99, null), default)).Success);
    }

    [Fact]
    public async Task Without_a_signed_in_user_every_call_fails()
    {
        _user.UserId.Returns(0);

        Assert.False((await new GetNotificationsQueryHandler(_repo, _user).Handle(new GetNotificationsQuery(null), default)).Success);
        Assert.False((await new GetUnreadNotificationCountQueryHandler(_repo, _user).Handle(new GetUnreadNotificationCountQuery(null), default)).Success);
        Assert.False((await new GetNotificationByIdQueryHandler(_repo, _user).Handle(new GetNotificationByIdQuery(1, null), default)).Success);
        Assert.False((await new MarkNotificationReadCommandHandler(_repo, _user).Handle(new MarkNotificationReadCommand(1, null), default)).Success);
        Assert.False((await new MarkNotificationUnreadCommandHandler(_repo, _user).Handle(new MarkNotificationUnreadCommand(2, null), default)).Success);
        Assert.False((await new DeleteNotificationCommandHandler(_repo, _user).Handle(new DeleteNotificationCommand(1, null), default)).Success);
        Assert.Equal(4, _db.Notifications.AsNoTracking().Count());
    }

    // ---- changing ----

    [Fact]
    public async Task Marking_read_and_unread_changes_my_notification()
    {
        Assert.True((await new MarkNotificationReadCommandHandler(_repo, _user).Handle(new MarkNotificationReadCommand(1, null), default)).Success);
        Assert.True(_db.Notifications.AsNoTracking().Single(x => x.Id == 1).IsRead);

        Assert.True((await new MarkNotificationUnreadCommandHandler(_repo, _user).Handle(new MarkNotificationUnreadCommand(2, 1), default)).Success);
        Assert.False(_db.Notifications.AsNoTracking().Single(x => x.Id == 2).IsRead);
    }

    [Fact]
    public async Task Someone_elses_or_another_companys_notification_cannot_be_marked_and_stays_unchanged()
    {
        Assert.False((await new MarkNotificationReadCommandHandler(_repo, _user).Handle(new MarkNotificationReadCommand(4, null), default)).Success);
        Assert.False((await new MarkNotificationReadCommandHandler(_repo, _user).Handle(new MarkNotificationReadCommand(1, 2), default)).Success);
        Assert.False((await new MarkNotificationUnreadCommandHandler(_repo, _user).Handle(new MarkNotificationUnreadCommand(4, null), default)).Success);

        Assert.False(_db.Notifications.AsNoTracking().Single(x => x.Id == 4).IsRead);
        Assert.False(_db.Notifications.AsNoTracking().Single(x => x.Id == 1).IsRead);
    }

    [Fact]
    public async Task Deleting_removes_only_my_notification_in_the_right_company()
    {
        var handler = new DeleteNotificationCommandHandler(_repo, _user);

        Assert.False((await handler.Handle(new DeleteNotificationCommand(4, null), default)).Success);     // someone else's
        Assert.False((await handler.Handle(new DeleteNotificationCommand(1, 2), default)).Success);        // wrong company
        Assert.False((await handler.Handle(new DeleteNotificationCommand(99, null), default)).Success);
        Assert.Equal(4, _db.Notifications.AsNoTracking().Count());

        Assert.True((await handler.Handle(new DeleteNotificationCommand(1, 1), default)).Success);
        Assert.True((await handler.Handle(new DeleteNotificationCommand(3, null), default)).Success);
        Assert.Equal(new[] { 2, 4 }, _db.Notifications.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Id));
    }
}
