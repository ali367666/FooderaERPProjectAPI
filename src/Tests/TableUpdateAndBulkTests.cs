using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.RestaurantTable.Dtos.Request;
using Application.RestaurantTables.Commands.CreateBulk;
using Application.RestaurantTables.Commands.Update;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;
using Table = Domain.Entities.RestaurantTable;

namespace Tests;

public class TableUpdateAndBulkTests
{
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly IRestaurantSectionRepository _sections = Substitute.For<IRestaurantSectionRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    public TableUpdateAndBulkTests()
    {
        _user.CompanyId.Returns(1);
        _tables.RestaurantExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
        _sections.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 10, RestaurantId = 2 });
        _sections.GetByIdAsync(11, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 11, RestaurantId = 9 });
    }

    private Table Existing(int? sectionId = 10)
    {
        var t = new Table { Id = 5, CompanyId = 1, RestaurantId = 2, SectionId = sectionId, Name = "Old", Capacity = 2, Note = "n" };
        _tables.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(t);
        return t;
    }

    private Task<Application.RestaurantTables.Dtos.RestaurantTableResponse> Update(int id = 5, Action<UpdateRestaurantTableRequest>? tweak = null)
    {
        var r = new UpdateRestaurantTableRequest { RestaurantId = 2, Name = " T1 ", Capacity = 4, IsActive = true };
        tweak?.Invoke(r);
        return new UpdateRestaurantTableCommandHandler(_tables, _sections, _user, _audit,
            NullLogger<UpdateRestaurantTableCommandHandler>.Instance)
            .Handle(new UpdateRestaurantTableCommand { Id = id, Request = r }, default);
    }

    [Fact]
    public async Task Updating_changes_the_fields_trims_the_name_and_keeps_the_hall_when_none_is_sent()
    {
        var t = Existing();

        var r = await Update(tweak: x => { x.Note = "  "; x.Capacity = null; });

        Assert.Equal("T1", t.Name);
        Assert.Equal(0, t.Capacity);
        Assert.Null(t.Note);
        Assert.Equal(10, t.SectionId);
        Assert.Equal("T1", r.Name);
        _tables.Received(1).Update(t);
        await _tables.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_without_a_picked_company_updates_a_table_in_the_branchs_company()
    {
        var t = Existing();
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(0);
        _tables.GetRestaurantCompanyIdAsync(2, Arg.Any<CancellationToken>()).Returns(1);

        var r = await Update();

        Assert.Equal("T1", r.Name);
        _tables.Received(1).Update(t);
    }

    [Fact]
    public async Task Hall_zero_takes_the_table_out_of_its_hall_and_a_valid_hall_moves_it()
    {
        var t = Existing();
        await Update(tweak: x => x.SectionId = 0);
        Assert.Null(t.SectionId);

        await Update(tweak: x => x.SectionId = 10);
        Assert.Equal(10, t.SectionId);
    }

    [Fact]
    public async Task A_missing_table_branch_or_hall_and_a_taken_name_stop_the_update()
    {
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Update(99));
        Assert.Equal("Masa tapılmadı.", ex.Message);

        var t = Existing();
        ex = await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: x => x.RestaurantId = 3));
        Assert.Equal("Filial tapılmadı.", ex.Message);

        ex = await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: x => x.SectionId = 99));
        Assert.Contains("Zal tapılmadı", ex.Message);

        _tables.ExistsByNameAsync(1, 2, 10, 5, "T1", Arg.Any<CancellationToken>()).Returns(true);
        ex = await Assert.ThrowsAnyAsync<Exception>(() => Update());
        Assert.Contains("artıq mövcuddur", ex.Message);

        Assert.Equal("Old", t.Name);
        await _tables.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_hall_of_another_branch_is_refused()
    {
        Existing();
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: x => x.SectionId = 11));
        Assert.Contains("Zal tapılmadı", ex.Message);
    }

    [Fact]
    public async Task A_failing_audit_does_not_undo_the_update()
    {
        var t = Existing();
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("audit down"));

        await Update();

        Assert.Equal("T1", t.Name);
    }

    // ---- bulk ----

    private Task<Application.RestaurantTable.Dtos.Response.CreateRestaurantTablesBulkResponse> Bulk(Action<CreateRestaurantTablesBulkRequest>? tweak = null)
    {
        var r = new CreateRestaurantTablesBulkRequest { RestaurantId = 2, Count = 3, Prefix = "Masa", Capacity = 4 };
        tweak?.Invoke(r);
        return new CreateRestaurantTablesBulkCommandHandler(_tables, _sections, _user, _audit,
            NullLogger<CreateRestaurantTablesBulkCommandHandler>.Instance)
            .Handle(new CreateRestaurantTablesBulkCommand(r), default);
    }

    [Fact]
    public async Task Bulk_creates_numbered_tables_in_a_grid_and_saves_once()
    {
        _tables.GetAllByRestaurantAsync(1, 2, Arg.Any<CancellationToken>()).Returns(new List<Table>());
        var added = new List<Table>();
        await _tables.AddAsync(Arg.Do<Table>(added.Add), Arg.Any<CancellationToken>());

        var r = await Bulk();

        Assert.Equal(3, r.Created);
        Assert.Equal(new[] { "Masa 1", "Masa 2", "Masa 3" }, r.Names);
        Assert.Equal(3, added.Count);
        Assert.All(added, t => { Assert.Equal(1, t.CompanyId); Assert.Equal(4, t.Capacity); Assert.True(t.IsActive); });
        Assert.Equal(3, added.Select(t => (t.PosX, t.PosY)).Distinct().Count());
        await _tables.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bulk_continues_after_the_highest_number_of_the_same_hall_only()
    {
        _tables.GetAllByRestaurantAsync(1, 2, Arg.Any<CancellationToken>()).Returns(new List<Table>
        {
            new() { Name = "Masa 4", SectionId = 10, PosY = 0, Height = 80 },
            new() { Name = "Masa 9", SectionId = null, PosY = 0, Height = 80 }
        });

        var r = await Bulk(x => { x.SectionId = 10; x.Count = 2; });

        Assert.Equal(new[] { "Masa 5", "Masa 6" }, r.Names);
    }

    [Fact]
    public async Task Bulk_refuses_a_missing_branch_or_a_hall_of_another_branch_and_saves_nothing()
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Bulk(x => x.RestaurantId = 3));
        Assert.Equal("Filial tapılmadı.", ex.Message);

        await Assert.ThrowsAsync<BadRequestException>(() => Bulk(x => x.SectionId = 11));
        await Assert.ThrowsAsync<BadRequestException>(() => Bulk(x => x.SectionId = 99));

        await _tables.DidNotReceive().AddAsync(Arg.Any<Table>(), Arg.Any<CancellationToken>());
        await _tables.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bulk_survives_a_failing_audit()
    {
        _tables.GetAllByRestaurantAsync(1, 2, Arg.Any<CancellationToken>()).Returns(new List<Table>());
        _audit.LogAsync(Arg.Any<AuditLogEntry>(), Arg.Any<CancellationToken>()).Returns<Task>(_ => throw new Exception("audit down"));

        Assert.Equal(3, (await Bulk()).Created);
    }
}
