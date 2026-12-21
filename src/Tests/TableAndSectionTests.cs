using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.RestaurantSection.Commands;
using Application.RestaurantSection.Dtos;
using Application.RestaurantTable.Dtos.Request;
using Application.RestaurantTables.Commands.Create;
using Application.RestaurantTables.Commands.Delete;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class TableAndSectionTests
{
    private readonly IRestaurantSectionRepository _sections = Substitute.For<IRestaurantSectionRepository>();
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly IOrderRepository _openOrders = Substitute.For<IOrderRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public TableAndSectionTests()
    {
        _user.CompanyId.Returns(1);
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 2 });
        _tables.RestaurantExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
    }

    // ---- sections ----

    private Task<RestaurantSectionResponse> CreateSection(Action<CreateRestaurantSectionRequest>? tweak = null)
    {
        var r = new CreateRestaurantSectionRequest { RestaurantId = 2, Name = " Terrace ", IsBanquet = true, Type = RestaurantTableType.Masa };
        tweak?.Invoke(r);
        return new CreateRestaurantSectionCommandHandler(_sections, _restaurants, _user).Handle(new CreateRestaurantSectionCommand(r), default);
    }

    [Fact]
    public async Task A_section_is_created_trimmed_under_the_company()
    {
        var r = await CreateSection();

        await _sections.Received(1).AddAsync(
            Arg.Is<RestaurantSection>(s => s.CompanyId == 1 && s.RestaurantId == 2 && s.Name == "Terrace" && s.IsBanquet && s.IsActive),
            Arg.Any<CancellationToken>());
        Assert.Equal("Terrace", r.Name);
    }

    [Fact]
    public async Task A_section_needs_a_branch_of_the_company_and_a_unique_name()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSection(r => r.RestaurantId = 3));
        await Assert.ThrowsAsync<NotFoundException>(() => CreateSection(r => r.RestaurantId = 99));
        _sections.ExistsByNameAsync(2, "Terrace", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateSection());
        await _sections.DidNotReceive().AddAsync(Arg.Any<RestaurantSection>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_section_changes_it_and_refuses_a_missing_one_or_a_taken_name()
    {
        var s = new RestaurantSection { Id = 5, CompanyId = 1, RestaurantId = 2, Name = "Old" };
        _sections.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(s);
        var h = new UpdateRestaurantSectionCommandHandler(_sections, _user);

        await h.Handle(new UpdateRestaurantSectionCommand(new UpdateRestaurantSectionRequest { Id = 5, Name = " New ", IsActive = false, IsBanquet = true }), default);
        Assert.Equal("New", s.Name);
        Assert.False(s.IsActive);
        Assert.True(s.IsBanquet);

        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new UpdateRestaurantSectionCommand(new UpdateRestaurantSectionRequest { Id = 9, Name = "x" }), default));
        _sections.ExistsByNameAsync(2, "Taken", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new UpdateRestaurantSectionCommand(new UpdateRestaurantSectionRequest { Id = 5, Name = "Taken" }), default));
    }

    [Fact]
    public async Task The_pos_tile_size_of_a_hall_is_kept_cleared_back_to_auto_and_refused_out_of_range()
    {
        var s = new RestaurantSection { Id = 5, CompanyId = 1, RestaurantId = 2, Name = "Zal", IsBanquet = true };
        _sections.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(s);
        var h = new SetRestaurantSectionPosTileSizeCommandHandler(_sections, _user);

        var r = await h.Handle(new SetRestaurantSectionPosTileSizeCommand(5, 0.8m), default);
        Assert.Equal(0.8m, s.PosTileSize);
        Assert.Equal(0.8m, r.PosTileSize);
        Assert.True(s.IsBanquet);

        await h.Handle(new SetRestaurantSectionPosTileSizeCommand(5, null), default);
        Assert.Null(s.PosTileSize);

        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new SetRestaurantSectionPosTileSizeCommand(5, 0.4m), default));
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new SetRestaurantSectionPosTileSizeCommand(5, 1.6m), default));
        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new SetRestaurantSectionPosTileSizeCommand(9, 1m), default));
        Assert.Null(s.PosTileSize);
    }

    [Fact]
    public async Task The_pos_tile_size_of_the_all_halls_view_is_kept_on_the_branch_and_refused_for_another_company()
    {
        var branch = new Restaurant { Id = 2, CompanyId = 1 };
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(branch);
        var set = new SetPosAllHallsTileSizeCommandHandler(_restaurants, _user);
        var get = new Application.RestaurantSection.Queries.GetPosAllHallsTileSizeQueryHandler(_restaurants, _user);

        await set.Handle(new SetPosAllHallsTileSizeCommand(2, 0.7m), default);
        Assert.Equal(0.7m, branch.PosAllHallsTileSize);
        Assert.Equal(0.7m, (await get.Handle(new Application.RestaurantSection.Queries.GetPosAllHallsTileSizeQuery(2), default)).Size);

        await set.Handle(new SetPosAllHallsTileSizeCommand(2, null), default);
        Assert.Null(branch.PosAllHallsTileSize);

        await Assert.ThrowsAsync<BadRequestException>(() => set.Handle(new SetPosAllHallsTileSizeCommand(2, 2m), default));
        // Branch 3 belongs to company 2.
        await Assert.ThrowsAsync<NotFoundException>(() => set.Handle(new SetPosAllHallsTileSizeCommand(3, 1m), default));
    }

    [Fact]
    public async Task Deleting_a_section_frees_its_tables_first()
    {
        var s = new RestaurantSection { Id = 5, CompanyId = 1, RestaurantId = 2 };
        var inside = new RestaurantTable { Id = 1, SectionId = 5 };
        var other = new RestaurantTable { Id = 2, SectionId = 6 };
        _sections.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(s);
        _tables.GetAllByRestaurantAsync(1, 2, Arg.Any<CancellationToken>()).Returns(new List<RestaurantTable> { inside, other });
        var h = new DeleteRestaurantSectionCommandHandler(_sections, _tables, _user);

        await h.Handle(new DeleteRestaurantSectionCommand(5), default);

        Assert.Null(inside.SectionId);
        Assert.Equal(6, other.SectionId);
        _tables.DidNotReceive().Update(other);
        _sections.Received(1).Delete(s);
        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new DeleteRestaurantSectionCommand(9), default));
    }

    // ---- tables ----

    private Task<Application.RestaurantTables.Dtos.RestaurantTableResponse> CreateTable(Action<CreateRestaurantTableRequest>? tweak = null)
    {
        var r = new CreateRestaurantTableRequest { RestaurantId = 2, Name = " T1 ", Capacity = null, Note = " ", SectionId = 0 };
        tweak?.Invoke(r);
        return new CreateRestaurantTableCommandHandler(_tables, _sections, _user, Substitute.For<IAuditLogService>(), NullLogger<CreateRestaurantTableCommandHandler>.Instance)
            .Handle(new CreateRestaurantTableCommand { Request = r }, default);
    }

    [Fact]
    public async Task A_table_is_created_free_active_and_without_a_hall_when_none_is_given()
    {
        await CreateTable();

        await _tables.Received(1).AddAsync(
            Arg.Is<RestaurantTable>(t => t.CompanyId == 1 && t.RestaurantId == 2 && t.Name == "T1" && t.Capacity == 0
                && t.IsActive && !t.IsOccupied && t.SectionId == null && t.Note == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_table_can_go_in_a_hall_of_the_same_branch_only()
    {
        _sections.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 7, RestaurantId = 2 });
        _sections.GetByIdAsync(8, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 8, RestaurantId = 5 });

        await CreateTable(r => r.SectionId = 7);
        await _tables.Received(1).AddAsync(Arg.Is<RestaurantTable>(t => t.SectionId == 7), Arg.Any<CancellationToken>());

        await Assert.ThrowsAnyAsync<Exception>(() => CreateTable(r => r.SectionId = 8));
        await Assert.ThrowsAnyAsync<Exception>(() => CreateTable(r => r.SectionId = 99));
    }

    [Fact]
    public async Task A_table_needs_a_branch_of_the_company_and_a_name_free_in_its_hall()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => CreateTable(r => r.RestaurantId = 3));

        _tables.ExistsByNameAsync(1, 2, null, "T1", Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAnyAsync<Exception>(() => CreateTable());
        await _tables.DidNotReceive().AddAsync(Arg.Any<RestaurantTable>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_occupied_or_missing_table_cannot_be_deleted()
    {
        var free = new RestaurantTable { Id = 1, CompanyId = 1, Name = "A" };
        var busy = new RestaurantTable { Id = 2, CompanyId = 1, Name = "B" };
        _openOrders.HasOpenOrderForTableAsync(2, 1, Arg.Any<CancellationToken>()).Returns(true);
        _tables.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(free);
        _tables.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(busy);
        var h = new DeleteRestaurantTableCommandHandler(_tables, _user, Substitute.For<IAuditLogService>(), NullLogger<DeleteRestaurantTableCommandHandler>.Instance, _openOrders);

        await h.Handle(new DeleteRestaurantTableCommand { Id = 1 }, default);
        _tables.Received(1).Delete(free);

        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new DeleteRestaurantTableCommand { Id = 2 }, default));
        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new DeleteRestaurantTableCommand { Id = 3 }, default));
        _tables.DidNotReceive().Delete(busy);
    }
}
