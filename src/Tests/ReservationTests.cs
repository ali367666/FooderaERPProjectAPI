using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reservations.Commands.ChangeStatus;
using Application.Reservations.Commands.Create;
using Application.Reservations.Commands.Extend;
using Application.Reservations.Commands.Move;
using Application.Reservations.Dtos;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

internal static class ReservationFixtures
{
    public static ICurrentUserService User(params string[] permissions)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        user.UserId.Returns(5);
        user.HasPermission(Arg.Any<string>()).Returns(ci => permissions.Contains((string)ci[0]));
        return user;
    }

    public static IReservationRepository Repo(Reservation? existing, Reservation? clash = null)
    {
        var repo = Substitute.For<IReservationRepository>();
        repo.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(existing);
        repo.FindOverlappingAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(clash);
        return repo;
    }

    /// <summary>Branch 2 of company 1 with tables 3 and 4; table 8 belongs to branch 9.</summary>
    public static IRestaurantTableRepository Tables()
    {
        var repo = Substitute.For<IRestaurantTableRepository>();
        repo.RestaurantExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
        repo.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 3, RestaurantId = 2, IsActive = true });
        repo.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 4, RestaurantId = 2, IsActive = true });
        repo.GetByIdAsync(8, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantTable { Id = 8, RestaurantId = 9, IsActive = true });
        return repo;
    }

    public static Reservation Res(ReservationStatus status = ReservationStatus.Pending, int? tableId = 3) => new()
    {
        Id = 9, CompanyId = 1, RestaurantId = 2, TableId = tableId, GuestName = "Ali", GuestPhone = "1", Status = status,
        ReservationDate = DateTime.Today.AddDays(1), ReservationTime = TimeSpan.FromHours(19), DurationMinutes = 90
    };
}

public class CreateReservationTests
{
    private static CreateReservationCommand Cmd(string time = "19:30", int? tableId = 3, int duration = 0) => new()
    {
        Request = new CreateReservationRequest
        {
            RestaurantId = 2, TableId = tableId, GuestName = "  Ali ", GuestPhone = " 050 ", GuestCount = 4,
            ReservationDate = DateTime.Today.AddDays(1).AddHours(5), ReservationTime = time, DurationMinutes = duration, DepositAmount = 20m
        }
    };

    [Fact]
    public async Task A_reservation_is_saved_trimmed_for_the_callers_company_with_the_default_duration()
    {
        var repo = ReservationFixtures.Repo(null);
        var handler = new CreateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User());

        await handler.Handle(Cmd(), default);

        await repo.Received(1).AddAsync(
            Arg.Is<Reservation>(r => r.CompanyId == 1 && r.GuestName == "Ali" && r.GuestPhone == "050" && r.DurationMinutes == 90
                                     && r.ReservationTime == new TimeSpan(19, 30, 0) && r.ReservationDate == r.ReservationDate.Date && r.DepositAmount == 20m),
            Arg.Any<CancellationToken>());
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_bad_time_format_is_refused()
    {
        var repo = ReservationFixtures.Repo(null);
        await Assert.ThrowsAnyAsync<Exception>(() => new CreateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User()).Handle(Cmd("evening"), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_table_that_is_already_booked_then_is_refused()
    {
        var repo = ReservationFixtures.Repo(null, clash: ReservationFixtures.Res());
        await Assert.ThrowsAsync<BadRequestException>(() => new CreateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User()).Handle(Cmd(), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Without_a_table_there_is_no_clash_check()
    {
        var repo = ReservationFixtures.Repo(null, clash: ReservationFixtures.Res());
        await new CreateReservationCommandHandler(repo, ReservationFixtures.Tables(), ReservationFixtures.User()).Handle(Cmd(tableId: null), default);
        await repo.Received(1).AddAsync(Arg.Any<Reservation>(), Arg.Any<CancellationToken>());
    }
}

public class ChangeReservationStatusTests
{
    private static ChangeReservationStatusCommand Cmd(string action) => new() { Id = 9, Action = action };

    [Theory]
    [InlineData("confirm", ReservationStatus.Confirmed)]
    [InlineData("seat", ReservationStatus.Seated)]
    [InlineData("complete", ReservationStatus.Completed)]
    [InlineData("NoShow", ReservationStatus.NoShow)]
    [InlineData("CONFIRM", ReservationStatus.Confirmed)]
    public async Task Each_action_sets_its_status(string action, ReservationStatus expected)
    {
        var r = ReservationFixtures.Res();
        var handler = new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationConfirm));

        await handler.Handle(Cmd(action), default);

        Assert.Equal(expected, r.Status);
    }

    [Fact]
    public async Task Confirming_records_who_and_when()
    {
        var r = ReservationFixtures.Res();
        await new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationConfirm)).Handle(Cmd("confirm"), default);

        Assert.Equal(5, r.ConfirmedByUserId);
        Assert.NotNull(r.ConfirmedAt);
    }

    [Fact]
    public async Task Cancelling_needs_the_cancel_permission_not_the_confirm_one()
    {
        var r = ReservationFixtures.Res();
        var withConfirmOnly = new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationConfirm));
        await Assert.ThrowsAnyAsync<Exception>(() => withConfirmOnly.Handle(Cmd("cancel"), default));
        Assert.Equal(ReservationStatus.Pending, r.Status);

        var withCancel = new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationCancel));
        await withCancel.Handle(Cmd("cancel"), default);
        Assert.Equal(ReservationStatus.Cancelled, r.Status);
    }

    [Fact]
    public async Task A_user_without_permission_cannot_confirm()
    {
        var r = ReservationFixtures.Res();
        await Assert.ThrowsAnyAsync<Exception>(() => new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User()).Handle(Cmd("confirm"), default));
        Assert.Equal(ReservationStatus.Pending, r.Status);
    }

    [Theory]
    [InlineData("confirm")]
    [InlineData("seat")]
    [InlineData("complete")]
    [InlineData("cancel")]
    [InlineData("noshow")]
    public async Task A_completed_reservation_cannot_be_changed_by_any_action(string action)
    {
        var r = ReservationFixtures.Res(ReservationStatus.Completed);
        var user = ReservationFixtures.User(AppPermissions.ReservationConfirm, AppPermissions.ReservationCancel);

        await Assert.ThrowsAsync<BadRequestException>(() => new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), user).Handle(Cmd(action), default));
        Assert.Equal(ReservationStatus.Completed, r.Status);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled, "seat")]
    [InlineData(ReservationStatus.Cancelled, "complete")]
    [InlineData(ReservationStatus.Cancelled, "noshow")]
    [InlineData(ReservationStatus.NoShow, "seat")]
    [InlineData(ReservationStatus.NoShow, "complete")]
    [InlineData(ReservationStatus.NoShow, "cancel")]
    public async Task A_cancelled_or_missed_reservation_cannot_jump_to_another_status(ReservationStatus from, string action)
    {
        var r = ReservationFixtures.Res(from);
        var user = ReservationFixtures.User(AppPermissions.ReservationConfirm, AppPermissions.ReservationCancel);

        await Assert.ThrowsAsync<BadRequestException>(() => new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), user).Handle(Cmd(action), default));
        Assert.Equal(from, r.Status);
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.NoShow)]
    public async Task A_cancelled_or_missed_reservation_can_be_confirmed_again(ReservationStatus from)
    {
        var r = ReservationFixtures.Res(from);

        await new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationConfirm)).Handle(Cmd("confirm"), default);

        Assert.Equal(ReservationStatus.Confirmed, r.Status);
        Assert.NotNull(r.ConfirmedAt);
    }

    [Fact]
    public async Task An_unknown_action_or_missing_reservation_is_refused()
    {
        var user = ReservationFixtures.User(AppPermissions.ReservationConfirm);
        await Assert.ThrowsAnyAsync<Exception>(() => new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(ReservationFixtures.Res()), user).Handle(Cmd("explode"), default));
        await Assert.ThrowsAnyAsync<Exception>(() => new ChangeReservationStatusCommandHandler(ReservationFixtures.Repo(null), user).Handle(Cmd("confirm"), default));
    }
}

public class ExtendReservationTests
{
    private static ExtendReservationCommand Cmd(int minutes) => new() { Id = 9, Minutes = minutes };

    [Fact]
    public async Task The_duration_grows_by_the_asked_minutes()
    {
        var r = ReservationFixtures.Res();
        await new ExtendReservationCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationUpdate)).Handle(Cmd(30), default);
        Assert.Equal(120, r.DurationMinutes);
    }

    [Fact]
    public async Task The_duration_never_passes_one_day()
    {
        var r = ReservationFixtures.Res();
        await new ExtendReservationCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationUpdate)).Handle(Cmd(100000), default);
        Assert.Equal(24 * 60, r.DurationMinutes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task The_extra_time_must_be_positive(int minutes)
    {
        var r = ReservationFixtures.Res();
        await Assert.ThrowsAsync<BadRequestException>(() => new ExtendReservationCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationUpdate)).Handle(Cmd(minutes), default));
    }

    [Fact]
    public async Task Extending_into_the_next_booking_of_the_table_is_refused()
    {
        var r = ReservationFixtures.Res();
        var handler = new ExtendReservationCommandHandler(ReservationFixtures.Repo(r, clash: ReservationFixtures.Res()), ReservationFixtures.User(AppPermissions.ReservationUpdate));

        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(Cmd(30), default));
        Assert.Equal(90, r.DurationMinutes);
    }

    [Theory]
    [InlineData(ReservationStatus.Seated)]
    [InlineData(ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.NoShow)]
    public async Task Only_an_active_reservation_can_be_extended(ReservationStatus status)
    {
        var r = ReservationFixtures.Res(status);
        await Assert.ThrowsAsync<BadRequestException>(() => new ExtendReservationCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User(AppPermissions.ReservationUpdate)).Handle(Cmd(30), default));
    }

    [Fact]
    public async Task Extending_needs_the_update_permission()
    {
        var r = ReservationFixtures.Res();
        await Assert.ThrowsAsync<BadRequestException>(() => new ExtendReservationCommandHandler(ReservationFixtures.Repo(r), ReservationFixtures.User()).Handle(Cmd(30), default));
    }
}

public class MoveReservationTests
{
    private static (MoveReservationCommandHandler Handler, Reservation Res) Build(
        Reservation? r = null, RestaurantTable? table = null, Reservation? clash = null, bool permitted = true)
    {
        r ??= ReservationFixtures.Res(tableId: 3);
        var tables = Substitute.For<IRestaurantTableRepository>();
        tables.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(table);
        var user = permitted ? ReservationFixtures.User(AppPermissions.ReservationUpdate) : ReservationFixtures.User();
        return (new MoveReservationCommandHandler(ReservationFixtures.Repo(r, clash), tables, user), r);
    }

    private static RestaurantTable Table(int id = 4, int restaurantId = 2, bool active = true, RestaurantTableType type = RestaurantTableType.Masa) =>
        new() { Id = id, Name = "T" + id, RestaurantId = restaurantId, IsActive = active, Type = type };

    [Fact]
    public async Task A_reservation_moves_to_a_free_table_of_its_branch()
    {
        var (handler, r) = Build(table: Table());
        await handler.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default);
        Assert.Equal(4, r.TableId);
    }

    [Fact]
    public async Task The_same_table_is_refused()
    {
        var (handler, _) = Build(table: Table(id: 3));
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new MoveReservationCommand { Id = 9, TableId = 3 }, default));
    }

    [Theory]
    [InlineData(false, 2, RestaurantTableType.Masa)]   // inactive
    [InlineData(true, 7, RestaurantTableType.Masa)]    // another branch
    [InlineData(true, 2, RestaurantTableType.Delivery)]
    [InlineData(true, 2, RestaurantTableType.TakeAway)]
    public async Task Only_a_real_active_table_of_the_same_branch_will_do(bool active, int restaurantId, RestaurantTableType type)
    {
        var (handler, r) = Build(table: Table(active: active, restaurantId: restaurantId, type: type));
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default));
        Assert.Equal(3, r.TableId);
    }

    [Fact]
    public async Task A_table_that_is_booked_at_that_time_is_refused()
    {
        var (handler, r) = Build(table: Table(), clash: ReservationFixtures.Res());
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default));
        Assert.Equal(3, r.TableId);
    }

    [Fact]
    public async Task A_banquet_or_a_finished_reservation_cannot_be_moved()
    {
        var banquet = ReservationFixtures.Res();
        banquet.IsBanquet = true;
        var (h1, _) = Build(r: banquet, table: Table());
        await Assert.ThrowsAsync<BadRequestException>(() => h1.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default));

        var (h2, _) = Build(r: ReservationFixtures.Res(ReservationStatus.Completed), table: Table());
        await Assert.ThrowsAsync<BadRequestException>(() => h2.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default));
    }

    [Fact]
    public async Task Moving_needs_the_update_permission()
    {
        var (handler, _) = Build(table: Table(), permitted: false);
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new MoveReservationCommand { Id = 9, TableId = 4 }, default));
    }
}
