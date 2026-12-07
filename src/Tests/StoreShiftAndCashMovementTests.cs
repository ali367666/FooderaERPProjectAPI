using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Cash.Commands.AddStoreCashMovement;
using Application.StoreMode.Cash.Commands.CloseStoreShift;
using Application.StoreMode.Cash.Commands.OpenStoreShift;
using Application.StoreMode.Cash.Commands.ReopenStoreShift;
using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Opening, closing and reopening a till shift and moving cash in and out of it (EF InMemory, real handlers).</summary>
public class StoreShiftAndCashMovementTests
{
    private const int Company = 1, Register = 1, Me = 7;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IIdentityAdminService _identity = Substitute.For<IIdentityAdminService>();
    private readonly IStaffCodeResolver _codes = Substitute.For<IStaffCodeResolver>();
    private readonly OpenStoreShiftCommandHandler _open;
    private readonly CloseStoreShiftCommandHandler _close;
    private readonly ReopenStoreShiftCommandHandler _reopen;
    private readonly AddStoreCashMovementCommandHandler _move;

    public StoreShiftAndCashMovementTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new InMemoryAppDbContext(options);

        _user.UserId.Returns(Me);
        _user.CompanyId.Returns(Company);
        _user.HasPermission(Arg.Any<string>()).Returns(true);

        var store = new StoreRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        var access = new StoreAccessService(new StoreAccessRepository(_db), _user);
        _open = new OpenStoreShiftCommandHandler(store, customers, _user, access);
        _close = new CloseStoreShiftCommandHandler(store, customers, _user);
        _reopen = new ReopenStoreShiftCommandHandler(store, _user);
        _move = new AddStoreCashMovementCommandHandler(store, customers, _user, new StoreApprovalService(_user, _identity, store, _codes));

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = Register, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K2" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 3, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "Off", IsActive = false });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 4, CompanyId = 2, RestaurantId = 1, WarehouseId = 1, Name = "Foreign" });
        _db.SaveChanges();
    }

    private Task<StoreShiftResponse> Open(int register = Register, decimal cash = 100m)
        => _open.Handle(new OpenStoreShiftCommand(new OpenStoreShiftRequest { StoreCashRegisterId = register, OpeningCash = cash }), default);

    private Task<StoreShiftReportResponse> Close(int id, decimal actual, string? note = null)
        => _close.Handle(new CloseStoreShiftCommand(id, new CloseStoreShiftRequest { ActualCash = actual, Note = note }), default);

    private Task<StoreShiftReportResponse> Move(int shift, StoreCashMovementType type, decimal amount, string? reason = "float", StoreApprovalRequest? approval = null)
        => _move.Handle(new AddStoreCashMovementCommand(shift, new StoreCashMovementRequest { Type = type, Amount = amount, Reason = reason!, Approval = approval }), default);

    private Task<StoreShiftResponse> Reopen(int id, string? reason = "miscount")
        => _reopen.Handle(new ReopenStoreShiftCommand(id, new ReopenStoreShiftRequest { Reason = reason! }), default);

    // ---- open ----

    [Fact]
    public async Task Opening_starts_an_open_shift_for_the_signed_in_cashier_with_the_rounded_opening_cash()
    {
        var s = await Open(cash: 100.005m);

        var row = _db.StoreCashShifts.AsNoTracking().Single();
        Assert.Equal((StoreShiftStatus.Open, Me, 100.01m, 1), (row.Status, row.CashierUserId, row.OpeningCash, row.RestaurantId));
        Assert.Equal(row.Id, s.Id);
    }

    [Fact]
    public async Task A_negative_opening_cash_a_missing_foreign_or_inactive_register_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Open(cash: -1m));
        await Assert.ThrowsAsync<BadRequestException>(() => Open(register: 99));
        await Assert.ThrowsAsync<BadRequestException>(() => Open(register: 4));
        await Assert.ThrowsAsync<BadRequestException>(() => Open(register: 3));
        Assert.Empty(_db.StoreCashShifts.AsNoTracking());
    }

    [Fact]
    public async Task One_open_shift_per_register_and_one_per_cashier()
    {
        await Open(Register);

        await Assert.ThrowsAsync<BadRequestException>(() => Open(Register));   // same till, same person
        await Assert.ThrowsAsync<BadRequestException>(() => Open(2));          // same person, other till

        _db.StoreCashShifts.Single().CashierUserId = 99;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Open(Register));   // someone else holds the till
        Assert.Equal(1, _db.StoreCashShifts.AsNoTracking().Count());
    }

    // ---- cash movements ----

    [Fact]
    public async Task Cash_in_and_out_change_the_expected_cash()
    {
        var shift = await Open(cash: 100m);

        var r = await Move(shift.Id, StoreCashMovementType.In, 50m);
        Assert.Equal((50m, 150m), (r.CashIn, r.ExpectedCash));

        r = await Move(shift.Id, StoreCashMovementType.Out, 30m, "bank");
        Assert.Equal((30m, 120m), (r.CashOut, r.ExpectedCash));
        Assert.Equal(2, r.CashMovements.Count);
    }

    [Fact]
    public async Task One_cannot_take_out_more_than_is_in_the_till()
    {
        var shift = await Open(cash: 100m);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.Out, 100.01m));

        Assert.Contains("Kassada bu qədər nağd yoxdur", ex.Message);
        await Move(shift.Id, StoreCashMovementType.Out, 100m);
    }

    [Fact]
    public async Task A_movement_needs_a_positive_amount_a_reason_a_real_type_and_an_open_shift_of_the_cashier()
    {
        var shift = await Open();

        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.In, 0m));
        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.In, 5m, reason: " "));
        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, (StoreCashMovementType)99, 5m));
        await Assert.ThrowsAsync<NotFoundException>(() => Move(999, StoreCashMovementType.In, 5m));

        _db.StoreCashShifts.Single().CashierUserId = 99;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.In, 5m));

        _db.StoreCashShifts.Single().CashierUserId = Me;
        _db.StoreCashShifts.Single().Status = StoreShiftStatus.Closed;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.In, 5m));
        Assert.Empty(_db.StoreCashMovements.AsNoTracking());
    }

    [Fact]
    public async Task Without_the_permission_a_manager_approval_is_required_and_is_recorded()
    {
        var shift = await Open();
        _user.HasPermission(Arg.Any<string>()).Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.In, 5m));   // no approval at all

        _codes.ResolveAsync(Company, "1234", Arg.Any<CancellationToken>()).Returns(new User { Id = 9, CompanyId = Company });
        _identity.UserHoldsPermissionAsync(9, Company, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);

        await Move(shift.Id, StoreCashMovementType.In, 5m, approval: new StoreApprovalRequest { Code = "1234" });

        Assert.Equal(9, _db.StoreCashMovements.AsNoTracking().Single().ApprovedByUserId);
    }

    [Fact]
    public async Task A_wrong_manager_code_is_refused()
    {
        var shift = await Open();
        _user.HasPermission(Arg.Any<string>()).Returns(false);
        _codes.ResolveAsync(Company, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        await Assert.ThrowsAsync<BadRequestException>(() => Move(shift.Id, StoreCashMovementType.Out, 5m, approval: new StoreApprovalRequest { Code = "0000" }));

        Assert.Empty(_db.StoreCashMovements.AsNoTracking());
    }

    // ---- close / reopen ----

    [Fact]
    public async Task Closing_records_expected_actual_and_difference_and_frees_the_till()
    {
        var shift = await Open(cash: 100m);
        await Move(shift.Id, StoreCashMovementType.In, 20m);

        var r = await Close(shift.Id, 115m, " short ");

        var row = _db.StoreCashShifts.AsNoTracking().Single();
        Assert.Equal((StoreShiftStatus.Closed, 120m, 115m, -5m, "short", Me), (row.Status, row.ExpectedCash, row.ActualCash, row.CashDifference, row.CloseNote, row.ClosedByUserId));
        Assert.NotNull(row.ClosedAtUtc);
        Assert.True(r.IsFinal);
        await Open(Register);
    }

    [Fact]
    public async Task A_closed_shift_a_negative_count_or_a_missing_shift_cannot_be_closed()
    {
        var shift = await Open();

        await Assert.ThrowsAsync<BadRequestException>(() => Close(shift.Id, -1m));
        await Assert.ThrowsAsync<NotFoundException>(() => Close(999, 0m));
        await Close(shift.Id, 100m);
        await Assert.ThrowsAsync<BadRequestException>(() => Close(shift.Id, 100m));
    }

    [Fact]
    public async Task Another_cashiers_shift_is_closed_only_by_someone_with_report_permission()
    {
        var shift = await Open();
        _db.StoreCashShifts.Single().CashierUserId = 99;
        _db.SaveChanges();

        _user.HasPermission(Arg.Any<string>()).Returns(false);
        await Assert.ThrowsAsync<BadRequestException>(() => Close(shift.Id, 100m));

        _user.HasPermission(Domain.Constants.AppPermissions.StoreReportView).Returns(true);
        await Close(shift.Id, 100m);
        Assert.Equal(StoreShiftStatus.Closed, _db.StoreCashShifts.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task Reopening_clears_the_z_figures_and_keeps_the_old_ones_in_the_note()
    {
        var shift = await Open(cash: 100m);
        await Close(shift.Id, 90m, "first");

        await Reopen(shift.Id);

        var row = _db.StoreCashShifts.AsNoTracking().Single();
        Assert.Equal(StoreShiftStatus.Open, row.Status);
        Assert.Null(row.ClosedAtUtc);
        Assert.Null(row.ExpectedCash);
        Assert.Null(row.ActualCash);
        Assert.Null(row.CashDifference);
        Assert.Contains("miscount", row.CloseNote);
        Assert.Contains("gözlənilən 100", row.CloseNote);
        Assert.Contains("faktiki 90", row.CloseNote);
    }

    [Fact]
    public async Task Reopening_needs_a_reason_a_closed_shift_and_a_free_till_and_cashier()
    {
        var shift = await Open();
        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(shift.Id));            // still open
        await Close(shift.Id, 100m);

        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(shift.Id, " "));
        await Assert.ThrowsAsync<NotFoundException>(() => Reopen(999));

        await Open(Register);                                                              // someone opened the till again
        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(shift.Id));
    }
}
