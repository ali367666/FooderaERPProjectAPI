using Application.Banquets.Services;
using Application.Common.Exceptions;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>
/// The banquet and reservation screens ask "which of these tables are taken?" for a whole hall at once. These tests run the real repositories
/// and the checker on the InMemory database, so they pin the answer of the batch queries, not just that a query happens.
/// </summary>
public class BatchTableCheckTests
{
    private static readonly DateTime Day = new(2026, 12, 10);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ReservationRepository _reservations;
    private readonly OrderRepository _orders;
    private readonly BanquetTableChecker _checker;

    public BatchTableCheckTests()
    {
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        for (var i = 1; i <= 4; i++)
            _db.RestaurantTables.Add(new RestaurantTable { Id = i, CompanyId = 1, RestaurantId = 1, Name = $"Masa {i}", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 5, CompanyId = 1, RestaurantId = 2, Name = "Sahil 1", Capacity = 4 });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 6, CompanyId = 1, RestaurantId = 1, Name = "Köhnə", Capacity = 4, IsActive = false });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 7, CompanyId = 1, RestaurantId = 1, Name = "Çatdırılma", Capacity = 1, Type = RestaurantTableType.Delivery });
        _db.SaveChanges();

        _reservations = new ReservationRepository(_db);
        _orders = new OrderRepository(_db);
        _checker = new BanquetTableChecker(new RestaurantTableRepository(_db), _orders, _reservations);
    }

    private Reservation Reserve(int id, int? tableId, int hour, int minutes = 90, ReservationStatus status = ReservationStatus.Confirmed,
        int companyId = 1, string guest = "Əli", params int[] banquetTables)
    {
        var r = new Reservation
        {
            Id = id, CompanyId = companyId, RestaurantId = 1, TableId = tableId, GuestName = guest, GuestPhone = "055",
            GuestCount = 2, ReservationDate = Day, ReservationTime = TimeSpan.FromHours(hour), DurationMinutes = minutes, Status = status,
            IsBanquet = banquetTables.Length > 0,
        };
        foreach (var t in banquetTables)
            r.BanquetTables.Add(new ReservationTable { CompanyId = companyId, TableId = t });
        _db.Reservations.Add(r);
        _db.SaveChanges();
        return r;
    }

    private void OpenOrder(int id, int tableId, OrderStatus status = OrderStatus.Open, int companyId = 1, params int[] banquetTables)
    {
        var o = new Order
        {
            Id = id, CompanyId = companyId, OrderNumber = $"O-{id}", RestaurantId = 1, TableId = tableId, WaiterId = 1,
            Status = status, OpenedAt = Day,
        };
        foreach (var t in banquetTables)
            o.BanquetTables.Add(new OrderTable { CompanyId = companyId, TableId = t });
        _db.Orders.Add(o);
        _db.SaveChanges();
    }

    // ---- who is taken: branch cards and the POS search ----

    [Fact]
    public async Task Branch_cards_count_every_table_with_an_open_bill_as_taken()
    {
        OpenOrder(1, 1, banquetTables: new[] { 1, 2 });      // a banquet on two tables
        OpenOrder(2, 3, OrderStatus.Paid);                   // paid: free again

        var cards = await new RestaurantTableRepository(_db).GetCardsAsync(1, 1, null, default);

        Assert.Equal(2, cards.Occupied);
        Assert.Equal(cards.Total - 2, cards.Free);
    }

    [Fact]
    public async Task A_banquet_bill_is_found_from_any_of_its_tables()
    {
        _db.Employees.Add(new Domain.Entities.Employee { Id = 1, CompanyId = 1, FirstName = "Aysel", LastName = "Q" });
        OpenOrder(1, 1, banquetTables: new[] { 1, 2 });

        var found = Assert.Single(await _orders.GetActiveForTablesAsync(1, new[] { 2 }, default));

        Assert.Equal(1, found.Id);
        Assert.Equal(new[] { 1, 2 }, found.BanquetTables.Select(x => x.TableId).Order());
    }

    // ---- FindOverlappingForTablesAsync ----

    [Fact]
    public async Task Only_the_tables_with_an_overlapping_reservation_are_in_the_result()
    {
        Reserve(1, tableId: 1, hour: 19);

        var clashes = await _reservations.FindOverlappingForTablesAsync(1, new[] { 1, 2, 3 }, Day.AddHours(19.5), 60, null, default);

        Assert.Equal(new[] { 1 }, clashes.Keys.ToArray());
        Assert.Equal(1, clashes[1].Id);
    }

    [Fact]
    public async Task A_banquet_reservation_blocks_every_one_of_its_tables_and_the_main_table()
    {
        Reserve(1, tableId: 1, hour: 19, banquetTables: new[] { 2, 3 });

        var clashes = await _reservations.FindOverlappingForTablesAsync(1, new[] { 1, 2, 3, 4 }, Day.AddHours(19), 60, null, default);

        Assert.Equal(new[] { 1, 2, 3 }, clashes.Keys.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_reservation_that_ends_when_the_other_starts_is_not_a_clash()
    {
        Reserve(1, tableId: 1, hour: 18, minutes: 60);   // 18:00-19:00

        var clashes = await _reservations.FindOverlappingForTablesAsync(1, new[] { 1 }, Day.AddHours(19), 60, null, default);

        Assert.Empty(clashes);
    }

    [Fact]
    public async Task The_earliest_reservation_is_the_reason_when_two_overlap()
    {
        Reserve(1, tableId: 1, hour: 20, guest: "Gec");
        Reserve(2, tableId: 1, hour: 19, guest: "Tez");

        var clashes = await _reservations.FindOverlappingForTablesAsync(1, new[] { 1 }, Day.AddHours(19), 180, null, default);

        Assert.Equal("Tez", clashes[1].GuestName);
    }

    [Fact]
    public async Task Cancelled_reservations_other_companies_and_the_excluded_one_do_not_block()
    {
        Reserve(1, tableId: 1, hour: 19, status: ReservationStatus.Cancelled);
        Reserve(2, tableId: 2, hour: 19, companyId: 2);
        Reserve(3, tableId: 3, hour: 19);

        var clashes = await _reservations.FindOverlappingForTablesAsync(1, new[] { 1, 2, 3 }, Day.AddHours(19), 60, excludeReservationId: 3, default);

        Assert.Empty(clashes);
    }

    [Fact]
    public async Task No_tables_means_no_clashes_and_no_query_needed()
    {
        Reserve(1, tableId: 1, hour: 19);

        Assert.Empty(await _reservations.FindOverlappingForTablesAsync(1, Array.Empty<int>(), Day.AddHours(19), 60, null, default));
    }

    [Fact]
    public async Task The_batch_and_the_single_table_check_agree()
    {
        Reserve(1, tableId: 1, hour: 19, banquetTables: new[] { 2 });

        foreach (var tableId in new[] { 1, 2, 3 })
        {
            var single = await _reservations.FindOverlappingAsync(1, tableId, Day.AddHours(19), 60, null, default);
            var batch = await _reservations.FindOverlappingForTablesAsync(1, new[] { tableId }, Day.AddHours(19), 60, null, default);
            Assert.Equal(single is not null, batch.ContainsKey(tableId));
        }
    }

    // ---- GetTableIdsWithOpenOrderAsync ----

    [Fact]
    public async Task A_table_with_an_open_order_is_busy_and_so_are_the_tables_of_an_open_banquet_order()
    {
        OpenOrder(1, tableId: 1);
        OpenOrder(2, tableId: 2, banquetTables: new[] { 3 });

        var busy = await _orders.GetTableIdsWithOpenOrderAsync(new[] { 1, 2, 3, 4 }, 1, default);

        Assert.Equal(new[] { 1, 2, 3 }, busy.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Paid_and_cancelled_orders_and_other_companies_do_not_make_a_table_busy()
    {
        OpenOrder(1, tableId: 1, status: OrderStatus.Paid);
        OpenOrder(2, tableId: 2, status: OrderStatus.Cancelled);
        OpenOrder(3, tableId: 3, companyId: 2);

        Assert.Empty(await _orders.GetTableIdsWithOpenOrderAsync(new[] { 1, 2, 3 }, 1, default));
    }

    [Fact]
    public async Task Only_the_asked_tables_are_reported_busy()
    {
        OpenOrder(1, tableId: 1, banquetTables: new[] { 2 });

        var busy = await _orders.GetTableIdsWithOpenOrderAsync(new[] { 2 }, 1, default);

        Assert.Equal(new[] { 2 }, busy.ToArray());
    }

    [Fact]
    public async Task No_tables_asked_means_none_busy()
    {
        OpenOrder(1, tableId: 1);

        Assert.Empty(await _orders.GetTableIdsWithOpenOrderAsync(Array.Empty<int>(), 1, default));
    }

    // ---- BanquetTableChecker.GetReasonsAsync ----

    [Fact]
    public async Task With_a_start_the_reasons_are_the_reservations_and_free_tables_are_left_out()
    {
        Reserve(1, tableId: 2, hour: 19, guest: "Vüsal");
        var tables = _db.RestaurantTables.Where(t => t.Id <= 3).ToList();

        var reasons = await _checker.GetReasonsAsync(1, tables, Day.AddHours(19), 60, default);

        Assert.Single(reasons);
        Assert.Equal("Rezerv: 19:00 üçün Vüsal adına.", reasons[2]);
    }

    [Fact]
    public async Task Without_a_start_the_reasons_are_the_open_orders()
    {
        OpenOrder(1, tableId: 1);
        var tables = _db.RestaurantTables.Where(t => t.Id <= 3).ToList();

        var reasons = await _checker.GetReasonsAsync(1, tables, null, 240, default);

        Assert.Equal(new[] { 1 }, reasons.Keys.ToArray());
        Assert.Equal("Dolu: bu masada açıq sifariş var.", reasons[1]);
    }

    [Fact]
    public async Task The_batch_reason_is_the_same_text_as_the_single_table_reason()
    {
        Reserve(1, tableId: 1, hour: 19, guest: "Nigar");
        OpenOrder(2, tableId: 2);
        var table1 = _db.RestaurantTables.Single(t => t.Id == 1);
        var table2 = _db.RestaurantTables.Single(t => t.Id == 2);

        var booked = await _checker.GetBookedReasonAsync(1, table1, Day.AddHours(19), 60, default);
        var busy = await _checker.GetBusyReasonNowAsync(1, table2, default);

        Assert.Equal(booked, (await _checker.GetReasonsAsync(1, new[] { table1 }, Day.AddHours(19), 60, default))[1]);
        Assert.Equal(busy, (await _checker.GetReasonsAsync(1, new[] { table2 }, null, 240, default))[2]);
    }

    // ---- BanquetTableChecker.LoadTablesAsync ----

    [Fact]
    public async Task The_chosen_tables_come_back_in_the_order_given_without_repeats()
    {
        var tables = await _checker.LoadTablesAsync(1, 1, new[] { 3, 1, 3, 2 }, default);

        Assert.Equal(new[] { 3, 1, 2 }, tables.Select(t => t.Id).ToArray());
    }

    [Theory]
    [InlineData(5)]    // another branch
    [InlineData(6)]    // inactive
    [InlineData(7)]    // delivery table
    [InlineData(99)]   // does not exist
    public async Task A_table_that_is_not_a_real_dine_in_table_of_the_branch_is_refused(int tableId)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => _checker.LoadTablesAsync(1, 1, new[] { 1, tableId }, default));
    }

    [Fact]
    public async Task At_least_one_table_must_be_picked()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => _checker.LoadTablesAsync(1, 1, Array.Empty<int>(), default));
    }
}
