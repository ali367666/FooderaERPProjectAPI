using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class NotificationServiceTests
{
    private readonly INotificationRepository _repo = Substitute.For<INotificationRepository>();
    private readonly NotificationService _service;

    public NotificationServiceTests() => _service = new NotificationService(_repo, NullLogger<NotificationService>.Instance);

    [Fact]
    public async Task A_new_notification_is_unread_and_belongs_to_the_user_and_company()
    {
        Notification? saved = null;
        await _repo.AddAsync(Arg.Do<Notification>(n => saved = n), Arg.Any<CancellationToken>());

        await _service.CreateAsync(5, 2, "Başlıq", "Mətn", "StockRequest", referenceId: 9, referenceType: "Request");

        Assert.NotNull(saved);
        Assert.False(saved!.IsRead);
        Assert.Equal((5, 2, 9), (saved.UserId, saved.CompanyId, saved.ReferenceId));
        Assert.Equal(5, saved.CreatedByUserId);                       // the user themself when nobody else is named
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_sender_is_kept_when_one_is_named()
    {
        Notification? saved = null;
        await _repo.AddAsync(Arg.Do<Notification>(n => saved = n), Arg.Any<CancellationToken>());

        await _service.CreateAsync(5, 2, "t", "m", "x", createdByUserId: 8);

        Assert.Equal(8, saved!.CreatedByUserId);
    }

    [Fact]
    public async Task Marking_read_saves_once_and_does_nothing_for_one_already_read()
    {
        var unread = new Notification { Id = 1, IsRead = false };
        var read = new Notification { Id = 2, IsRead = true };
        _repo.GetByIdAsync(1, 5, 2, Arg.Any<CancellationToken>()).Returns(unread);
        _repo.GetByIdAsync(2, 5, 2, Arg.Any<CancellationToken>()).Returns(read);

        await _service.MarkAsReadAsync(1, 5, 2);
        await _service.MarkAsReadAsync(2, 5, 2);

        Assert.True(unread.IsRead);
        await _repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Someone_elses_or_a_missing_notification_is_not_found()
    {
        _repo.GetByIdAsync(1, 5, 2, Arg.Any<CancellationToken>()).Returns((Notification?)null);

        await Assert.ThrowsAnyAsync<Exception>(() => _service.MarkAsReadAsync(1, 5, 2));
        await _repo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
