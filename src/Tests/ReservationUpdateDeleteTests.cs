using Application.Common.Exceptions;
using Application.Reservations.Commands.Create;
using Application.Reservations.Commands.Delete;
using Application.Reservations.Commands.Update;
using Application.Reservations.Dtos;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class ReservationUpdateDeleteTests
{
    private static UpdateReservationCommand Update(int id = 9, int? tableId = 3, string time = "20:00", int duration = 0, Action<UpdateReservationRequest>? tweak = null)
    {
        var r = new UpdateReservationRequest
        {
            TableId = tableId, GuestName = " Vali ", GuestPhone = " 070 ", GuestEmail = " v@x.az ", GuestCount = 6,
            ReservationDate = DateTime.Today.AddDays(2).AddHours(7), ReservationTime = time, DurationMinutes = duration, Note = " window "
        };
        tweak?.Invoke(r);
        return new UpdateReservationCommand { Id = id, Request = r };
    }

    private static UpdateReservationCommandHandler Handler(Reservation? existing, Reservation? clash = null)
        => new(ReservationFixtures.Repo(existing, clash), ReservationFixtures.Tables(), ReservationFixtures.User());

    [Fact]
    public async Task Updating_saves_trimmed_fields_the_new_time_and_the_default_duration()
    {
        var r = ReservationFixtures.Res();
        var repo = ReservationFixtures.Repo(r);

        var response = await new UpdateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User())
            .Handle(Update(), default);

        Assert.Equal(("Vali", "070", "v@x.az", 6, "window"), (r.GuestName, r.GuestPhone, r.GuestEmail, r.GuestCount, r.Note));
        Assert.Equal(new TimeSpan(20, 0, 0), r.ReservationTime);
        Assert.Equal(DateTime.Today.AddDays(2), r.ReservationDate);
        Assert.Equal(90, r.DurationMinutes);
        Assert.Equal("Vali", response.GuestName);
        repo.Received(1).Update(r);
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_deposit_is_kept_when_not_sent()
    {
        var r = ReservationFixtures.Res();
        r.DepositAmount = 15m;

        await Handler(r).Handle(Update(), default);

        Assert.Equal(15m, r.DepositAmount);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.Completed)]
    public async Task A_cancelled_or_completed_reservation_cannot_be_changed(ReservationStatus status)
    {
        var r = ReservationFixtures.Res(status);

        await Assert.ThrowsAnyAsync<Exception>(() => Handler(r).Handle(Update(), default));
        Assert.Equal("Ali", r.GuestName);
    }

    [Fact]
    public async Task A_missing_reservation_or_a_bad_time_is_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Handler(null).Handle(Update(), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Handler(ReservationFixtures.Res()).Handle(Update(time: "late"), default));
    }

    [Fact]
    public async Task A_clash_on_the_table_is_refused_for_active_reservations()
    {
        var r = ReservationFixtures.Res();

        await Assert.ThrowsAsync<BadRequestException>(() => Handler(r, clash: ReservationFixtures.Res()).Handle(Update(), default));
        Assert.Equal("Ali", r.GuestName);
    }

    [Fact]
    public async Task A_table_of_another_branch_or_company_is_refused()
    {
        var r = ReservationFixtures.Res();

        await Assert.ThrowsAsync<BadRequestException>(() => Handler(r).Handle(Update(tableId: 8), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Handler(r).Handle(Update(tableId: 99), default));
        Assert.Equal(3, r.TableId);
    }

    [Fact]
    public async Task A_reservation_can_be_taken_off_its_table_and_moved_to_a_table_of_its_branch()
    {
        var r = ReservationFixtures.Res();

        await Handler(r).Handle(Update(tableId: 4), default);
        Assert.Equal(4, r.TableId);

        await Handler(r).Handle(Update(tableId: null), default);
        Assert.Null(r.TableId);
    }

    // ---- create: the branch and table must be the company's own ----

    private static CreateReservationCommand Create(int restaurantId = 2, int? tableId = 3) => new()
    {
        Request = new CreateReservationRequest
        {
            RestaurantId = restaurantId, TableId = tableId, GuestName = "Ali", GuestPhone = "1", GuestCount = 2,
            ReservationDate = DateTime.Today.AddDays(1), ReservationTime = "19:00"
        }
    };

    [Fact]
    public async Task Creating_refuses_a_branch_or_a_table_that_is_not_the_companys_own()
    {
        var repo = ReservationFixtures.Repo(null);
        var handler = new CreateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User());

        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Create(restaurantId: 9), default));   // branch of someone else
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Create(tableId: 8), default));        // table of another branch
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Create(tableId: 99), default));       // no such table

        await repo.DidNotReceive().AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
    }

    // ---- delete ----

    [Fact]
    public async Task Deleting_removes_the_reservation_of_the_callers_company_only()
    {
        var r = ReservationFixtures.Res();
        var repo = ReservationFixtures.Repo(r);

        await new DeleteReservationCommandHandler(repo, ReservationFixtures.User()).Handle(new DeleteReservationCommand { Id = 9 }, default);

        repo.Received(1).Remove(r);
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        var none = ReservationFixtures.Repo(null);
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new DeleteReservationCommandHandler(none, ReservationFixtures.User()).Handle(new DeleteReservationCommand { Id = 9 }, default));
        none.DidNotReceive().Remove(Arg.Any<Reservation>());
    }
}
