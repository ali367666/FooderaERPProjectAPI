using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Printer.Commands;
using Application.Printer.Dtos;
using Domain.Entities;
using NSubstitute;
using Xunit;

namespace Tests;

public class PrinterTests
{
    private readonly IPrinterRepository _repo = Substitute.For<IPrinterRepository>();
    private readonly IPrinterStationTypeRepository _stations = Substitute.For<IPrinterStationTypeRepository>();
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public PrinterTests()
    {
        _restaurants.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 7, CompanyId = 1 });
        _user.CompanyId.Returns(1);
        _stations.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new PrinterStationType { Id = 3, Name = "Mətbəx" });
    }

    private Task<PrinterResponse> Create(Action<CreatePrinterRequest>? tweak = null)
    {
        var r = new CreatePrinterRequest { RestaurantId = 7, Name = " Kitchen ", StationTypeId = 3, IpAddress = " 10.0.0.5 " };
        tweak?.Invoke(r);
        return new CreatePrinterCommandHandler(_repo, _stations, _restaurants, _user).Handle(new CreatePrinterCommand(r), default);
    }

    private Task<PrinterResponse> Update(int id, Action<UpdatePrinterRequest>? tweak = null)
    {
        var r = new UpdatePrinterRequest { Id = id, Name = " Bar ", StationTypeId = 3, IpAddress = " 10.0.0.9 ", Port = 9101 };
        tweak?.Invoke(r);
        return new UpdatePrinterCommandHandler(_repo, _stations, _user).Handle(new UpdatePrinterCommand(r), default);
    }

    [Fact]
    public async Task A_printer_is_created_trimmed_under_the_company_with_its_station_name()
    {
        var r = await Create();

        await _repo.Received(1).AddAsync(
            Arg.Is<Printer>(p => p.CompanyId == 1 && p.RestaurantId == 7 && p.Name == "Kitchen" && p.IpAddress == "10.0.0.5" && p.Port == 9100),
            Arg.Any<CancellationToken>());
        Assert.Equal("Mətbəx", r.StationTypeName);
    }

    [Fact]
    public async Task A_duplicate_name_in_the_branch_or_unknown_station_is_refused()
    {
        _repo.ExistsByNameAsync(7, "Kitchen", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => Create());
        await Assert.ThrowsAsync<NotFoundException>(() => Create(r => { r.Name = "Other"; r.StationTypeId = 99; }));
        await _repo.DidNotReceive().AddAsync(Arg.Any<Printer>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_branch_of_another_company_or_a_missing_one_is_refused()
    {
        _restaurants.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 8, CompanyId = 2 });
        await Assert.ThrowsAsync<NotFoundException>(() => Create(r => r.RestaurantId = 8));
        await Assert.ThrowsAsync<NotFoundException>(() => Create(r => r.RestaurantId = 99));
        await _repo.DidNotReceive().AddAsync(Arg.Any<Printer>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_primary_or_chief_printer_takes_the_flag_from_the_old_one()
    {
        var oldPrimary = new Printer { Id = 1, IsPrimary = true };
        var oldChief = new Printer { Id = 2, IsChiefPrinter = true };
        _repo.GetPrimaryAsync(1, 7, null, Arg.Any<CancellationToken>()).Returns(oldPrimary);
        _repo.GetChiefAsync(1, 7, null, Arg.Any<CancellationToken>()).Returns(oldChief);

        await Create(r => { r.IsPrimary = true; r.IsChiefPrinter = true; });

        Assert.False(oldPrimary.IsPrimary);
        Assert.False(oldChief.IsChiefPrinter);
        _repo.Received(1).Update(oldPrimary);
        _repo.Received(1).Update(oldChief);
    }

    [Fact]
    public async Task A_plain_printer_leaves_the_existing_primary_alone()
    {
        var oldPrimary = new Printer { Id = 1, IsPrimary = true };
        _repo.GetPrimaryAsync(1, 7, null, Arg.Any<CancellationToken>()).Returns(oldPrimary);

        await Create();

        Assert.True(oldPrimary.IsPrimary);
        _repo.DidNotReceive().Update(Arg.Any<Printer>());
    }

    [Fact]
    public async Task Updating_changes_the_fields_and_moves_the_primary_flag()
    {
        var printer = new Printer { Id = 5, CompanyId = 1, RestaurantId = 7, Name = "Old" };
        var oldPrimary = new Printer { Id = 1, IsPrimary = true };
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(printer);
        _repo.GetPrimaryAsync(1, 7, 5, Arg.Any<CancellationToken>()).Returns(oldPrimary);

        var r = await Update(5, x => x.IsPrimary = true);

        Assert.Equal("Bar", printer.Name);
        Assert.Equal("10.0.0.9", printer.IpAddress);
        Assert.Equal(9101, printer.Port);
        Assert.True(printer.IsPrimary);
        Assert.False(oldPrimary.IsPrimary);
        Assert.Equal("Mətbəx", r.StationTypeName);
    }

    [Fact]
    public async Task A_printer_that_is_already_primary_does_not_disturb_others_on_update()
    {
        var printer = new Printer { Id = 5, CompanyId = 1, RestaurantId = 7, IsPrimary = true };
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(printer);

        await Update(5, x => x.IsPrimary = true);

        await _repo.DidNotReceive().GetPrimaryAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_a_missing_printer_a_taken_name_or_unknown_station_is_refused()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Update(99));

        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Printer { Id = 5, CompanyId = 1, RestaurantId = 7 });
        _repo.ExistsByNameAsync(7, "Bar", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => Update(5));

        _repo.ExistsByNameAsync(7, "Bar", 5, Arg.Any<CancellationToken>()).Returns(false);
        await Assert.ThrowsAsync<NotFoundException>(() => Update(5, x => x.StationTypeId = 99));
    }

    [Fact]
    public async Task Deleting_unlinks_the_printer_from_menu_items_first()
    {
        var printer = new Printer { Id = 5, CompanyId = 1 };
        var a = new MenuItem { Id = 1, PrinterId = 5, SetPrinterId = 9 };
        var b = new MenuItem { Id = 2, PrinterId = 8, SetPrinterId = 5 };
        var c = new MenuItem { Id = 3, PrinterId = 8 };
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(printer);
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem> { a, b, c });

        await new DeletePrinterCommandHandler(_repo, _items, _user).Handle(new DeletePrinterCommand(5), default);

        Assert.Null(a.PrinterId); Assert.Equal(9, a.SetPrinterId);
        Assert.Equal(8, b.PrinterId); Assert.Null(b.SetPrinterId);
        Assert.Equal(8, c.PrinterId);
        _items.DidNotReceive().Update(c);
        _repo.Received(1).Delete(printer);
    }

    [Fact]
    public async Task Deleting_a_missing_printer_is_not_found()
        => await Assert.ThrowsAsync<NotFoundException>(() =>
            new DeletePrinterCommandHandler(_repo, _items, _user).Handle(new DeletePrinterCommand(1), default));
}
