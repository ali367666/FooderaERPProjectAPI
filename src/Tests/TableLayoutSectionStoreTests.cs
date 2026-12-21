using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTable.Commands.UpdateLayout;
using Application.RestaurantTable.Commands.UpdateSection;
using Domain.Entities;
using NSubstitute;
using Xunit;
using Table = Domain.Entities.RestaurantTable;

namespace Tests;

public class TableLayoutSectionStoreTests
{
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly IRestaurantSectionRepository _sections = Substitute.For<IRestaurantSectionRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public TableLayoutSectionStoreTests()
    {
        _user.CompanyId.Returns(1);
        _tables.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Table { Id = 5, CompanyId = 1, RestaurantId = 2, SectionId = 10, Name = "T" });
        _sections.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 10, RestaurantId = 2 });
        _sections.GetByIdAsync(11, 1, Arg.Any<CancellationToken>()).Returns(new RestaurantSection { Id = 11, RestaurantId = 9 });
        _tables.RestaurantExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
    }

    // ---- layout ----

    [Fact]
    public async Task Layout_saves_position_size_shape_and_rotation()
    {
        var r = await new UpdateTableLayoutCommandHandler(_tables, _user).Handle(new UpdateTableLayoutCommand
        {
            Id = 5,
            Request = new UpdateTableLayoutRequest { PosX = 30, PosY = 40, Width = 100, Height = 60, Shape = "round", Rotation = 90 }
        }, default);

        Assert.Equal((30, 40, 100, 60, "round", 90), (r.PosX, r.PosY, r.Width, r.Height, r.Shape, r.Rotation));
        await _tables.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Layout_of_a_missing_or_foreign_table_fails()
    {
        var h = new UpdateTableLayoutCommandHandler(_tables, _user);
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new UpdateTableLayoutCommand { Id = 99, Request = new UpdateTableLayoutRequest() }, default));
        Assert.Equal("Masa tapılmadı.", ex.Message);
    }

    // ---- section ----

    private Task<Application.RestaurantTables.Dtos.RestaurantTableResponse> Move(int id, int? sectionId)
        => new UpdateTableSectionCommandHandler(_tables, _sections, _user).Handle(new UpdateTableSectionCommand(id, sectionId), default);

    [Fact]
    public async Task A_table_moves_to_a_hall_of_its_own_branch_and_out_of_a_hall_with_null_or_zero()
    {
        Assert.Equal(10, (await Move(5, 10)).SectionId);
        Assert.Null((await Move(5, null)).SectionId);
        Assert.Null((await Move(5, 0)).SectionId);
    }

    [Fact]
    public async Task A_hall_of_another_branch_or_a_missing_hall_is_refused_and_the_table_stays_put()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Move(5, 11));
        await Assert.ThrowsAnyAsync<Exception>(() => Move(5, 99));
        await Assert.ThrowsAnyAsync<Exception>(() => Move(99, 10));
        await _tables.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
