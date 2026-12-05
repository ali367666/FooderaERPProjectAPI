using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Printer.Commands;
using Application.Printer.Queries;
using Application.WarehouseStock.Queries.GetDocumentById;
using Application.WarehouseStock.Queries.GetDocumentsByWarehouseId;
using Application.WarehouseStock.Queries.SearchDocuments;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Printing to a network printer, the printer lists, and the warehouse stock document reads. Real repositories on the InMemory database.</summary>
public class PrinterAndStockDocumentQueriesTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly INetworkPrinterService _network = Substitute.For<INetworkPrinterService>();

    public PrinterAndStockDocumentQueriesTests()
    {
        _user.CompanyId.Returns(1);
        _db.PrinterStationTypes.Add(new PrinterStationType { Id = 1, CompanyId = 1, Name = "Mətbəx" });
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.SaveChanges();
    }

    private void AddPrinter(int id, string name, int restaurant = 1, bool active = true, int company = 1, PrinterLanguage lang = PrinterLanguage.EscPos, bool drawer = false)
    {
        _db.Printers.Add(new Printer
        {
            Id = id, CompanyId = company, RestaurantId = restaurant, Name = name, StationTypeId = 1, IpAddress = "10.0.0.5", Port = 9101,
            IsActive = active, Language = lang, OpensDrawer = drawer,
        });
        _db.SaveChanges();
    }

    // ---- printing text ----

    private PrintToPrinterCommandHandler Print() => new(new PrinterRepository(_db), _network, _user);

    [Fact]
    public async Task Printing_sends_the_content_to_the_printers_address_and_language()
    {
        AddPrinter(1, "Mətbəx", lang: PrinterLanguage.Zpl);

        await Print().Handle(new PrintToPrinterCommand(1, "salam"), default);

        await _network.Received(1).PrintAsync("10.0.0.5", 9101, "salam", Arg.Any<CancellationToken>(), PrinterLanguage.Zpl);
    }

    [Fact]
    public async Task Printing_to_a_missing_foreign_or_switched_off_printer_is_refused_and_nothing_is_sent()
    {
        AddPrinter(1, "Köhnə", active: false);
        AddPrinter(2, "Başqa", company: 2);

        await Assert.ThrowsAsync<BadRequestException>(() => Print().Handle(new PrintToPrinterCommand(1, "x"), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Print().Handle(new PrintToPrinterCommand(2, "x"), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Print().Handle(new PrintToPrinterCommand(99, "x"), default));
        await _network.DidNotReceiveWithAnyArgs().PrintAsync(default!, default, default!, default);
    }

    // ---- printing a receipt image ----

    private PrintImageToPrinterCommandHandler PrintImage() => new(new PrinterRepository(_db), _network, _user);

    private static string Bits(int widthDots, int height) => Convert.ToBase64String(new byte[widthDots / 8 * height]);

    [Fact]
    public async Task A_receipt_image_goes_to_the_printer_as_raster_with_its_trailer_language_and_drawer()
    {
        AddPrinter(1, "Kassa", lang: PrinterLanguage.EscPos, drawer: true);

        await PrintImage().Handle(new PrintImageToPrinterCommand(1, 384, 10, Bits(384, 10), "kəs"), default);

        await _network.Received(1).PrintRasterAsync("10.0.0.5", 9101, 384, 10, Arg.Is<byte[]>(b => b.Length == 480), "kəs", Arg.Any<CancellationToken>(), PrinterLanguage.EscPos, true);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(100, 10)]          // not a multiple of eight
    [InlineData(1032, 10)]         // wider than 1024
    [InlineData(384, 0)]
    [InlineData(384, 20001)]
    public async Task A_receipt_image_of_an_impossible_size_is_refused(int width, int height)
    {
        AddPrinter(1, "Kassa");

        await Assert.ThrowsAsync<BadRequestException>(() => PrintImage().Handle(new PrintImageToPrinterCommand(1, width, height, "AAAA", null), default));
        await _network.DidNotReceiveWithAnyArgs().PrintRasterAsync(default!, default, default, default, default!, default, default);
    }

    [Fact]
    public async Task A_receipt_image_that_is_not_base64_or_does_not_match_its_size_is_refused()
    {
        AddPrinter(1, "Kassa");

        await Assert.ThrowsAsync<BadRequestException>(() => PrintImage().Handle(new PrintImageToPrinterCommand(1, 8, 2, "***not base64***", null), default));
        await Assert.ThrowsAsync<BadRequestException>(() => PrintImage().Handle(new PrintImageToPrinterCommand(1, 8, 2, Bits(8, 3), null), default));
    }

    [Fact]
    public async Task A_receipt_image_for_a_missing_or_switched_off_printer_is_refused()
    {
        AddPrinter(1, "Köhnə", active: false);

        await Assert.ThrowsAsync<BadRequestException>(() => PrintImage().Handle(new PrintImageToPrinterCommand(1, 8, 2, Bits(8, 2), null), default));
        await Assert.ThrowsAsync<NotFoundException>(() => PrintImage().Handle(new PrintImageToPrinterCommand(99, 8, 2, Bits(8, 2), null), default));
    }

    // ---- printer lists ----

    [Fact]
    public async Task The_printer_list_is_one_branchs_printers_by_name_with_the_station_name()
    {
        AddPrinter(1, "Zəngin");
        AddPrinter(2, "Alma");
        AddPrinter(3, "Sahil printeri", restaurant: 2);
        AddPrinter(4, "Başqa", company: 2);

        var r = await new GetAllPrintersQueryHandler(new PrinterRepository(_db), _user).Handle(new GetAllPrintersQuery(1), default);

        Assert.Equal(new[] { "Alma", "Zəngin" }, r.Select(x => x.Name).ToArray());
        Assert.Equal(("Mətbəx", "10.0.0.5", 9101), (r[0].StationTypeName, r[0].IpAddress, r[0].Port));
    }

    [Fact]
    public async Task Discovery_returns_what_the_discovery_service_finds()
    {
        var found = new List<DiscoveredPrinter> { new() { Name = "Epson", IpAddress = "10.0.0.9", Source = "network" } };
        var discovery = Substitute.For<IPrinterDiscoveryService>();
        discovery.DiscoverAsync(Arg.Any<CancellationToken>()).Returns(found);

        var r = await new DiscoverPrintersQueryHandler(discovery).Handle(new DiscoverPrintersQuery(), default);

        Assert.Same(found, r);
    }

    // ---- warehouse stock documents ----

    private void Doc(int id, string no, int warehouse = 1, int company = 1, WarehouseStockDocumentStatus status = WarehouseStockDocumentStatus.Draft, params (int Item, string Name)[] lines)
    {
        if (!_db.Warehouses.Any(w => w.Id == warehouse))
            _db.Warehouses.Add(new Warehouse { Id = warehouse, CompanyId = company, Name = $"Anbar {warehouse}", Type = WarehouseType.Restaurant, RestaurantId = 1 });
        if (!_db.Categories.Any(c => c.Id == 1))
            _db.Categories.Add(new StockCategory { Id = 1, CompanyId = 1, Name = "Ümumi" });
        var d = new WarehouseStockDocument { Id = id, CompanyId = company, DocumentNo = no, WarehouseId = warehouse, Status = status };
        foreach (var l in lines)
        {
            if (!_db.StockItems.Any(s => s.Id == l.Item))
                _db.StockItems.Add(new StockItem { Id = l.Item, CompanyId = company, Name = l.Name, CategoryId = 1 });
            d.Lines.Add(new WarehouseStockLine { CompanyId = company, StockItemId = l.Item, Quantity = 2m, UnitId = 1 });
        }
        _db.WarehouseStockDocuments.Add(d);
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    private GetWarehouseStockDocumentByIdQueryHandler One() =>
        new(new Infrastructure.Repositories.WarehouseStockDocumentRepository(_db), _user, NullLogger<GetWarehouseStockDocumentByIdQueryHandler>.Instance);

    [Fact]
    public async Task One_document_comes_back_with_its_warehouse_status_and_lines_in_order()
    {
        Doc(1, "WD-1", status: WarehouseStockDocumentStatus.Approved, lines: new[] { (1, "Düyü"), (2, "Ət") });

        var r = await One().Handle(new GetWarehouseStockDocumentByIdQuery(1), default);

        Assert.True(r.Success);
        Assert.Equal(("WD-1", "Anbar 1", 1), (r.Data!.DocumentNo, r.Data.WarehouseName, r.Data.Status));
        Assert.Equal(new[] { "Düyü", "Ət" }, r.Data.Lines.Select(l => l.StockItemName).ToArray());
        Assert.Equal(2m, r.Data.Lines[0].Quantity);
    }

    [Fact]
    public async Task A_document_of_another_company_or_a_missing_one_is_reported_not_found_but_a_super_admin_may_read_any()
    {
        Doc(1, "WD-1", warehouse: 5, company: 2);

        Assert.False((await One().Handle(new GetWarehouseStockDocumentByIdQuery(1), default)).Success);
        Assert.False((await One().Handle(new GetWarehouseStockDocumentByIdQuery(99), default)).Success);

        _user.IsSuperAdmin.Returns(true);
        Assert.True((await One().Handle(new GetWarehouseStockDocumentByIdQuery(1), default)).Success);
    }

    private GetWarehouseStockDocumentsByWarehouseIdQueryHandler ByWarehouse() =>
        new(new Infrastructure.Repositories.WarehouseStockDocumentRepository(_db), _user, NullLogger<GetWarehouseStockDocumentsByWarehouseIdQueryHandler>.Instance);

    [Fact]
    public async Task The_documents_of_a_warehouse_come_newest_first_with_their_line_counts()
    {
        Doc(1, "WD-1", lines: new[] { (1, "Düyü") });
        Doc(2, "WD-2", lines: new[] { (1, "Düyü"), (2, "Ət") });
        Doc(3, "WD-3", warehouse: 2);

        var r = (await ByWarehouse().Handle(new GetWarehouseStockDocumentsByWarehouseIdQuery(1, null), default)).Data!;

        Assert.Equal(new[] { 2, 1 }, r.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 2, 1 }, r.Select(x => x.LineCount).ToArray());
        Assert.Equal("Anbar 1", r[0].WarehouseName);
    }

    [Fact]
    public async Task The_documents_of_a_warehouse_are_searched_by_number_id_or_a_line_items_name_and_only_the_companys_are_listed()
    {
        Doc(1, "WD-100", lines: new[] { (1, "Düyü") });
        Doc(2, "WD-200", lines: new[] { (2, "Ət") });
        Doc(3, "WD-300", warehouse: 9, company: 2);

        async Task<int[]> Ids(string? s) => (await ByWarehouse().Handle(new GetWarehouseStockDocumentsByWarehouseIdQuery(1, s), default)).Data!.Select(x => x.Id).OrderBy(x => x).ToArray();

        Assert.Equal(new[] { 1 }, await Ids(" wd-100 "));
        Assert.Equal(new[] { 2 }, await Ids("ət"));
        Assert.Equal(new[] { 2 }, await Ids("2"));
        Assert.Equal(new[] { 1, 2 }, await Ids(null));
        Assert.Empty(await Ids("yoxdur"));
    }

    [Fact]
    public async Task A_warehouses_documents_of_another_company_are_hidden_from_everyone_but_a_super_admin()
    {
        Doc(1, "WD-1", warehouse: 7, company: 2);

        Assert.Empty((await ByWarehouse().Handle(new GetWarehouseStockDocumentsByWarehouseIdQuery(7, null), default)).Data!);

        _user.IsSuperAdmin.Returns(true);
        Assert.Single((await ByWarehouse().Handle(new GetWarehouseStockDocumentsByWarehouseIdQuery(7, null), default)).Data!);
    }

    private SearchWarehouseStockDocumentsQueryHandler Search() =>
        new(new Infrastructure.Repositories.WarehouseStockDocumentRepository(_db), _user, NullLogger<SearchWarehouseStockDocumentsQueryHandler>.Instance);

    [Fact]
    public async Task The_document_search_covers_the_companys_documents_by_number_or_warehouse_name_newest_first()
    {
        Doc(1, "WD-100", warehouse: 1);
        Doc(2, "WD-200", warehouse: 2);
        Doc(3, "WD-300", warehouse: 9, company: 2);

        Assert.Equal(new[] { 2, 1 }, (await Search().Handle(new SearchWarehouseStockDocumentsQuery(1, null), default)).Data!.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 2 }, (await Search().Handle(new SearchWarehouseStockDocumentsQuery(1, "anbar 2"), default)).Data!.Select(x => x.Id).ToArray());
        Assert.Equal(new[] { 1 }, (await Search().Handle(new SearchWarehouseStockDocumentsQuery(1, "wd-1"), default)).Data!.Select(x => x.Id).ToArray());
    }

    [Fact]
    public async Task The_document_search_ignores_the_asked_company_unless_the_user_is_a_super_admin()
    {
        Doc(1, "WD-100", warehouse: 1);
        Doc(3, "WD-300", warehouse: 9, company: 2);

        Assert.Equal(new[] { 1 }, (await Search().Handle(new SearchWarehouseStockDocumentsQuery(2, null), default)).Data!.Select(x => x.Id).ToArray());

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal(new[] { 3 }, (await Search().Handle(new SearchWarehouseStockDocumentsQuery(2, null), default)).Data!.Select(x => x.Id).ToArray());
    }
}
