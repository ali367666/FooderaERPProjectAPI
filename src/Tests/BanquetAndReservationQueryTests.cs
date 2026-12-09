using Application.Banquets.Commands;
using Application.Banquets.Dtos;
using Application.Banquets.Queries;
using Application.Banquets.Services;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Orders.Commands.Create;
using Application.Orders.Queries.GetById;
using Application.Orders.Dtos;
using Application.Reservations.Queries;
using Application.Reservations.Queries.GetReservationCards;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Infrastructure.Persistence.Repositories;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>
/// The banquet screens and the reservation lists, on the real repositories and the real table checker over the InMemory database.
/// A banquet books or opens a whole hall at once, so the rules about which tables count and when a hall is "busy" are pinned here.
/// </summary>
public class BanquetAndReservationQueryTests
{
    private static readonly DateTime Day = new(2026, 12, 12);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly ReservationRepository _reservations;
    private readonly OrderRepository _orders;
    private readonly BanquetTableChecker _checker;

    public BanquetAndReservationQueryTests()
    {
        _user.CompanyId.Returns(1);
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.RestaurantSections.Add(new RestaurantSection { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Böyük zal", IsBanquet = true });
        _db.RestaurantSections.Add(new RestaurantSection { Id = 2, CompanyId = 1, RestaurantId = 1, Name = "Terras", IsBanquet = false });
        _db.RestaurantSections.Add(new RestaurantSection { Id = 3, CompanyId = 1, RestaurantId = 1, Name = "Bağlı zal", IsBanquet = true, IsActive = false });
        _db.RestaurantSections.Add(new RestaurantSection { Id = 4, CompanyId = 1, RestaurantId = 1, Name = "Boş zal", IsBanquet = true });
        // Hall 1: three tables (one inactive, one delivery table that must not count). Terrace: one table.
        Table(1, "Masa 1", section: 1, capacity: 8);
        Table(2, "Masa 2", section: 1, capacity: 6);
        Table(3, "Masa 10", section: 1, capacity: 4);
        Table(4, "Köhnə", section: 1, capacity: 12, active: false);
        Table(5, "Çatdırılma", section: 1, capacity: 1, type: RestaurantTableType.Delivery);
        Table(6, "Terras 1", section: 2, capacity: 4);
        Table(7, "Bağlı 1", section: 3, capacity: 4);
        _db.SaveChanges();

        _reservations = new ReservationRepository(_db);
        _orders = new OrderRepository(_db);
        _checker = new BanquetTableChecker(new RestaurantTableRepository(_db), _orders, _reservations);
    }

    private void Table(int id, string name, int section, int capacity, bool active = true, RestaurantTableType type = RestaurantTableType.Masa) =>
        _db.RestaurantTables.Add(new RestaurantTable
        {
            Id = id, CompanyId = 1, RestaurantId = 1, SectionId = section, Name = name, Capacity = capacity, IsActive = active, Type = type,
        });

    private Reservation Reserve(int id, int? tableId, int hour = 19, int minutes = 240, ReservationStatus status = ReservationStatus.Confirmed,
        bool banquet = false, int guests = 2, DateTime? day = null, int companyId = 1, params int[] banquetTables)
    {
        var r = new Reservation
        {
            Id = id, CompanyId = companyId, RestaurantId = 1, TableId = tableId, GuestName = $"Qonaq {id}", GuestPhone = "055", GuestCount = guests,
            ReservationDate = day ?? Day, ReservationTime = TimeSpan.FromHours(hour), DurationMinutes = minutes, Status = status, IsBanquet = banquet,
        };
        foreach (var t in banquetTables)
            r.BanquetTables.Add(new ReservationTable { CompanyId = companyId, TableId = t });
        _db.Reservations.Add(r);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
        return r;
    }

    private void OpenOrder(int id, int tableId)
    {
        _db.Orders.Add(new Order { Id = id, CompanyId = 1, OrderNumber = $"O-{id}", RestaurantId = 1, TableId = tableId, WaiterId = 1, Status = OrderStatus.Open });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private GetBanquetHallsQueryHandler HallsHandler() =>
        new(new RestaurantSectionRepository(_db), new RestaurantTableRepository(_db), _checker, _user);

    private GetBanquetTablesQueryHandler TablesHandler() => new(new RestaurantTableRepository(_db), _checker, _user);

    // ---- the halls ----

    [Fact]
    public async Task Only_active_banquet_halls_with_tables_are_listed_with_their_counted_tables_and_capacity()
    {
        var halls = await HallsHandler().Handle(new GetBanquetHallsQuery(1, null, null, null), default);

        var hall = Assert.Single(halls);
        Assert.Equal("Böyük zal", hall.Name);
        Assert.Equal(3, hall.TableCount);            // the inactive and the delivery table are not part of the hall
        Assert.Equal(18, hall.Capacity);
        Assert.True(hall.IsAvailable);
        Assert.Null(hall.BusyReason);
    }

    [Fact]
    public async Task A_hall_with_an_open_order_on_one_table_is_busy_now_and_says_which()
    {
        OpenOrder(1, 2);

        var hall = Assert.Single(await HallsHandler().Handle(new GetBanquetHallsQuery(1, null, null, null), default));

        Assert.False(hall.IsAvailable);
        Assert.Equal("Masa 2: Dolu: bu masada açıq sifariş var.", hall.BusyReason);
    }

    [Fact]
    public async Task With_a_date_and_time_a_hall_is_busy_only_when_a_booking_overlaps()
    {
        Reserve(1, tableId: 1, hour: 19);

        var clash = Assert.Single(await HallsHandler().Handle(new GetBanquetHallsQuery(1, Day, "20:00", 120), default));
        var after = Assert.Single(await HallsHandler().Handle(new GetBanquetHallsQuery(1, Day, "23:30", 120), default));
        var other = Assert.Single(await HallsHandler().Handle(new GetBanquetHallsQuery(1, Day.AddDays(1), "20:00", 120), default));

        Assert.False(clash.IsAvailable);
        Assert.StartsWith("Masa 1:", clash.BusyReason);
        Assert.True(after.IsAvailable);       // the booking ends at 23:00
        Assert.True(other.IsAvailable);
    }

    [Fact]
    public async Task A_wrong_time_text_is_refused_for_the_halls_and_the_tables()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => HallsHandler().Handle(new GetBanquetHallsQuery(1, Day, "gec", null), default));
        await Assert.ThrowsAsync<BadRequestException>(() => TablesHandler().Handle(new GetBanquetTablesQuery(1, null, Day, "xx", null), default));
    }

    // ---- the tables ----

    [Fact]
    public async Task The_tables_are_in_natural_order_and_leave_out_inactive_and_delivery_tables()
    {
        var tables = await TablesHandler().Handle(new GetBanquetTablesQuery(1, 1, null, null, null), default);

        Assert.Equal(new[] { "Masa 1", "Masa 2", "Masa 10" }, tables.Select(t => t.Name).ToArray());   // 2 before 10
        Assert.All(tables, t => Assert.Equal("Böyük zal", t.SectionName));
    }

    [Fact]
    public async Task Without_a_section_every_live_table_of_the_branch_is_listed()
    {
        var tables = await TablesHandler().Handle(new GetBanquetTablesQuery(1, null, null, null, null), default);

        Assert.Equal(5, tables.Count);       // 1, 2, 10, Terras 1, Bağlı 1
    }

    [Fact]
    public async Task A_table_is_marked_busy_by_an_open_order_or_a_banquet_booking_that_holds_it()
    {
        OpenOrder(1, 3);
        Reserve(2, tableId: 1, hour: 19, banquet: true, banquetTables: new[] { 2 });

        var now = await TablesHandler().Handle(new GetBanquetTablesQuery(1, 1, null, null, null), default);
        var booked = await TablesHandler().Handle(new GetBanquetTablesQuery(1, 1, Day, "20:00", 60), default);

        Assert.Equal(new[] { "Masa 10" }, now.Where(t => !t.IsAvailable).Select(t => t.Name).ToArray());
        Assert.Equal(new[] { "Masa 1", "Masa 2" }, booked.Where(t => !t.IsAvailable).Select(t => t.Name).OrderBy(x => x).ToArray());
    }

    // ---- booking a banquet ----

    private CreateBanquetReservationCommandHandler Booker() => new(_checker, _reservations, _user);

    private static CreateBanquetReservationRequest BanquetRequest(int? section = 1, params int[] tables) => new()
    {
        RestaurantId = 1, SectionId = section, TableIds = tables.ToList(), GuestName = "  Rəşad  ", GuestPhone = " 055 ", GuestCount = 60,
        ReservationDate = Day, ReservationTime = "19:00", DurationMinutes = 0, Note = "  toy  ",
    };

    [Fact]
    public async Task Booking_a_hall_holds_every_one_of_its_tables_and_trims_the_text()
    {
        var response = await Booker().Handle(new CreateBanquetReservationCommand(BanquetRequest()), default);

        var stored = _db.Reservations.Include(r => r.BanquetTables).Single();
        Assert.True(stored.IsBanquet);
        Assert.Equal(new[] { 1, 2, 3 }, stored.BanquetTables.Select(b => b.TableId).OrderBy(x => x).ToArray());
        Assert.Equal(1, stored.TableId);
        Assert.Equal(240, stored.DurationMinutes);            // no duration sent means the banquet default
        Assert.Equal(("Rəşad", "055", "toy"), (stored.GuestName, stored.GuestPhone, stored.Note));
        Assert.True(response.IsBanquet);
        Assert.Equal(3, response.BanquetTables.Count);
    }

    [Fact]
    public async Task Booking_by_explicit_tables_holds_just_those()
    {
        await Booker().Handle(new CreateBanquetReservationCommand(BanquetRequest(section: null, 2, 3)), default);

        Assert.Equal(new[] { 2, 3 }, _db.ReservationTables.Select(b => b.TableId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_hall_that_is_already_booked_for_the_time_cannot_be_booked_again()
    {
        Reserve(1, tableId: 2, hour: 20);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Booker().Handle(new CreateBanquetReservationCommand(BanquetRequest()), default));

        Assert.StartsWith("Masa 2:", ex.Message);
        Assert.Single(_db.Reservations);
    }

    [Theory]
    [InlineData("", "055", 10, "19:00")]
    [InlineData("Əli", "  ", 10, "19:00")]
    [InlineData("Əli", "055", 0, "19:00")]
    [InlineData("Əli", "055", 10, "axşam")]
    public async Task A_banquet_needs_a_name_a_phone_guests_and_a_real_time(string name, string phone, int guests, string time)
    {
        var request = BanquetRequest();
        (request.GuestName, request.GuestPhone, request.GuestCount, request.ReservationTime) = (name, phone, guests, time);

        await Assert.ThrowsAsync<BadRequestException>(() => Booker().Handle(new CreateBanquetReservationCommand(request), default));
        Assert.Empty(_db.Reservations);
    }

    [Theory]
    [InlineData(2)]    // a hall that is not a banquet hall
    [InlineData(3)]    // inactive
    [InlineData(4)]    // no tables
    [InlineData(99)]   // missing
    public async Task Only_an_active_banquet_hall_with_tables_can_be_booked(int sectionId)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Booker().Handle(new CreateBanquetReservationCommand(BanquetRequest(sectionId)), default));
    }

    // ---- opening a banquet order ----

    private OpenBanquetCommandHandler Opener() => new(_checker, _orders, _user, _mediator);

    private CreateOrderCommand? _createSent;

    private void OrderWillBeCreated(int orderId)
    {
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "A", LastName = "B" });
        _db.SaveChanges();
        // The order exists only once the create command has run - after the tables were checked.
        _mediator.Send(Arg.Any<CreateOrderCommand>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            _createSent = call.Arg<CreateOrderCommand>();
            _db.Orders.Add(new Order { Id = orderId, CompanyId = 1, OrderNumber = $"O-{orderId}", RestaurantId = 1, TableId = 1, WaiterId = 1, Status = OrderStatus.Open });
            _db.SaveChanges();
            _db.ChangeTracker.Clear();
            return new OrderResponse { Id = orderId };
        });
        _mediator.Send(Arg.Any<GetOrderByIdQuery>(), Arg.Any<CancellationToken>()).Returns(new OrderResponse { Id = orderId, IsBanquet = true });
    }

    [Fact]
    public async Task Opening_a_banquet_creates_the_order_on_the_first_table_and_links_all_the_tables()
    {
        OrderWillBeCreated(50);

        var response = await Opener().Handle(new OpenBanquetCommand(new OpenBanquetRequest { RestaurantId = 1, WaiterId = 1, TableIds = new() { 3, 1, 2 }, GuestCount = 40 }), default);

        Assert.True(response.IsBanquet);
        Assert.Equal((3, true, 40), (_createSent!.Request.TableId, _createSent.Request.IsBanquet, _createSent.Request.GuestCount));
        Assert.Equal(new[] { 1, 2, 3 }, _db.OrderTables.Where(t => t.OrderId == 50).Select(t => t.TableId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_banquet_is_not_opened_on_a_table_with_an_open_order_and_no_order_is_created()
    {
        OpenOrder(1, 2);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            Opener().Handle(new OpenBanquetCommand(new OpenBanquetRequest { RestaurantId = 1, WaiterId = 1, TableIds = new() { 1, 2 } }), default));

        Assert.StartsWith("Masa 2:", ex.Message);
        await _mediator.DidNotReceive().Send(Arg.Any<CreateOrderCommand>(), Arg.Any<CancellationToken>());
    }

    // ---- opening a booked banquet ----

    private OpenBanquetReservationCommandHandler ReservationOpener() => new(_reservations, _user, _mediator);

    [Fact]
    public async Task The_banquet_day_seats_the_booking_and_opens_the_order_on_its_tables_with_a_note()
    {
        Reserve(1, tableId: 1, banquet: true, guests: 50, banquetTables: new[] { 2, 3 });
        OpenBanquetCommand? sent = null;
        _mediator.Send(Arg.Do<OpenBanquetCommand>(c => sent = c), Arg.Any<CancellationToken>()).Returns(new OrderResponse { Id = 9 });

        var order = await ReservationOpener().Handle(new OpenBanquetReservationCommand(1, 4), default);

        Assert.Equal(9, order.Id);
        Assert.Equal(ReservationStatus.Seated, _db.Reservations.AsNoTracking().Single().Status);
        Assert.Equal(new[] { 1, 2, 3 }, sent!.Request.TableIds.OrderBy(x => x).ToArray());
        Assert.Equal(1, sent.Request.TableIds[0]);           // the main table comes first
        Assert.Equal((4, 50), (sent.Request.WaiterId, sent.Request.GuestCount));
        Assert.Contains("Banket: Qonaq 1 (055)", sent.Request.Note);
    }

    [Fact]
    public async Task If_opening_fails_the_booking_goes_back_to_what_it_was()
    {
        Reserve(1, tableId: 1, banquet: true, status: ReservationStatus.Pending, banquetTables: new[] { 2 });
        _mediator.Send(Arg.Any<OpenBanquetCommand>(), Arg.Any<CancellationToken>()).Returns<OrderResponse>(_ => throw new BadRequestException("Masa 2: Dolu"));

        await Assert.ThrowsAsync<BadRequestException>(() => ReservationOpener().Handle(new OpenBanquetReservationCommand(1, 4), default));

        Assert.Equal(ReservationStatus.Pending, _db.Reservations.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task Only_an_active_banquet_booking_of_the_company_can_be_opened()
    {
        Reserve(1, tableId: 1, banquet: false);
        Reserve(2, tableId: 2, banquet: true, status: ReservationStatus.Cancelled);
        Reserve(3, tableId: 3, banquet: true, companyId: 2);

        await Assert.ThrowsAsync<BadRequestException>(() => ReservationOpener().Handle(new OpenBanquetReservationCommand(1, 4), default));
        await Assert.ThrowsAsync<BadRequestException>(() => ReservationOpener().Handle(new OpenBanquetReservationCommand(2, 4), default));
        await Assert.ThrowsAsync<NotFoundException>(() => ReservationOpener().Handle(new OpenBanquetReservationCommand(3, 4), default));
        await Assert.ThrowsAsync<NotFoundException>(() => ReservationOpener().Handle(new OpenBanquetReservationCommand(99, 4), default));
        await _mediator.DidNotReceive().Send(Arg.Any<OpenBanquetCommand>(), Arg.Any<CancellationToken>());
    }

    // ---- the reservation lists ----

    [Fact]
    public async Task The_list_is_validated_before_the_database_is_asked()
    {
        var handler = new GetAllReservationsQueryHandler(_reservations, _user);

        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new GetAllReservationsQuery { FromTime = TimeSpan.FromHours(25) }, default));
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new GetAllReservationsQuery { ToTime = TimeSpan.FromMinutes(-5) }, default));
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new GetAllReservationsQuery
        {
            Date = Day, FromTime = TimeSpan.FromHours(20), ToTime = TimeSpan.FromHours(18),
        }, default));
    }

    [Fact]
    public async Task A_date_with_a_time_in_it_is_that_time_and_the_list_is_the_companys_own()
    {
        Reserve(1, tableId: 1, hour: 12);
        Reserve(2, tableId: 2, hour: 19);
        Reserve(3, tableId: 3, hour: 19, companyId: 2);
        var handler = new GetAllReservationsQueryHandler(_reservations, _user);

        var evening = await handler.Handle(new GetAllReservationsQuery { Date = Day.AddHours(19) }, default);   // exactly 19:00
        var all = await handler.Handle(new GetAllReservationsQuery { Date = Day }, default);

        Assert.Equal(new[] { 2 }, evening.Select(r => r.Id).ToArray());
        Assert.Equal(new[] { 1, 2 }, all.Select(r => r.Id).OrderBy(x => x).ToArray());
    }

    // ---- the tables a reservation can move to ----

    [Fact]
    public async Task The_move_list_leaves_out_its_own_table_taken_tables_inactive_and_delivery_ones()
    {
        Reserve(1, tableId: 1, hour: 19);                                         // the one being moved
        Reserve(2, tableId: 2, hour: 20);                                         // takes table 2 at the same time
        Reserve(3, tableId: 3, hour: 10, minutes: 60);                            // table 3 is only used in the morning
        var handler = new GetAvailableTablesForReservationQueryHandler(_reservations, new RestaurantTableRepository(_db), _user);

        var free = await handler.Handle(new GetAvailableTablesForReservationQuery { ReservationId = 1 }, default);

        Assert.Equal(new[] { 3, 6, 7 }, free.Select(t => t.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task The_move_list_of_an_unknown_reservation_is_refused()
    {
        var handler = new GetAvailableTablesForReservationQueryHandler(_reservations, new RestaurantTableRepository(_db), _user);

        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new GetAvailableTablesForReservationQuery { ReservationId = 99 }, default));
    }

    // ---- the cards ----

    [Fact]
    public async Task The_cards_count_the_days_bookings_the_expected_guests_the_banquets_and_the_arrived()
    {
        Reserve(1, tableId: 1, guests: 4);
        Reserve(2, tableId: 2, guests: 6, status: ReservationStatus.NoShow);
        Reserve(3, tableId: 3, guests: 50, banquet: true, status: ReservationStatus.Seated);
        Reserve(4, tableId: 4, guests: 9, status: ReservationStatus.Cancelled);
        Reserve(5, tableId: 6, guests: 3, status: ReservationStatus.Completed);
        Reserve(6, tableId: 6, guests: 8, day: Day.AddDays(1));
        Reserve(7, tableId: 6, guests: 8, companyId: 2);

        var cards = await new GetReservationCardsQueryHandler(_reservations, _user).Handle(new GetReservationCardsQuery(Day, null), default);

        Assert.Equal(4, cards.Count);                 // cancelled, other days and other companies are not counted
        Assert.Equal(57, cards.ExpectedGuests);       // 4 + 50 + 3, the no-show's six are not expected
        Assert.Equal(1, cards.Banquets);
        Assert.Equal(2, cards.Arrived);               // seated and completed
    }

    [Fact]
    public async Task The_cards_can_be_narrowed_to_one_branch()
    {
        Reserve(1, tableId: 1);
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.SaveChanges();
        _db.Reservations.Add(new Reservation { Id = 2, CompanyId = 1, RestaurantId = 2, GuestName = "x", GuestPhone = "1", GuestCount = 2, ReservationDate = Day, ReservationTime = TimeSpan.FromHours(19) });
        _db.SaveChanges();

        var handler = new GetReservationCardsQueryHandler(_reservations, _user);

        Assert.Equal(2, (await handler.Handle(new GetReservationCardsQuery(Day, null), default)).Count);
        Assert.Equal(1, (await handler.Handle(new GetReservationCardsQuery(Day, 2), default)).Count);
    }
}
