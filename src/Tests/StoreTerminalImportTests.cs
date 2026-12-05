using Application.Common.Interfaces;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade.Commands.ImportStorePurchaseFromTerminal;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Turning a data-collection terminal's file into a draft purchase (EF InMemory for the catalog, mediator replaced).</summary>
public class StoreTerminalImportTests
{
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly ImportStorePurchaseFromTerminalCommandHandler _handler;
    private SaveStorePurchaseRequest? _sent;

    public StoreTerminalImportTests()
    {
        var db = new InMemoryAppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);

        db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = 1, Name = "Süd", Sku = "SUD", SalePrice = 2m, PurchasePrice = 1.2m, Unit = UnitOfMeasure.Piece });
        db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = 1, Name = "Kartof", Sku = "KART", SalePrice = 1m, PurchasePrice = 0.4m, Unit = UnitOfMeasure.Kg });
        db.StoreProducts.Add(new StoreProduct { Id = 3, CompanyId = 1, Name = "Telefon", Sku = "TEL", SalePrice = 500m, Unit = UnitOfMeasure.Piece, TracksSerial = true });
        db.StoreProducts.Add(new StoreProduct { Id = 4, CompanyId = 1, Name = "Köhnə", Sku = "OLD", SalePrice = 1m, Unit = UnitOfMeasure.Piece, IsActive = false });
        db.StoreProducts.Add(new StoreProduct { Id = 5, CompanyId = 2, Name = "Foreign", Sku = "FOR", SalePrice = 1m, Unit = UnitOfMeasure.Piece });
        db.StoreProductBarcodes.Add(new StoreProductBarcode { CompanyId = 1, StoreProductId = 1, Barcode = "4780001" });
        db.SaveChanges();

        _mediator.Send(Arg.Any<SaveStorePurchaseCommand>(), Arg.Any<CancellationToken>()).Returns(ci =>
        {
            _sent = ci.Arg<SaveStorePurchaseCommand>().Request;
            return new StorePurchaseResponse { Id = 77 };
        });
        _handler = new ImportStorePurchaseFromTerminalCommandHandler(new StoreRepository(db), user, _mediator);
    }

    private Task<StorePurchaseTerminalImportResponse> Import(string text)
        => _handler.Handle(new ImportStorePurchaseFromTerminalCommand(3, 4, " INV-9 ", text), default);

    [Fact]
    public async Task Rows_by_barcode_or_sku_become_the_lines_of_one_draft_purchase()
    {
        var r = await Import("4780001;5;1.5\nKART;2,5\n");

        Assert.Equal((2, 77, 0), (r.Lines, r.Purchase!.Id, r.Skipped.Count));
        Assert.Equal((3, 4), (_sent!.SupplierId, _sent.WarehouseId));
        Assert.Equal("Terminaldan boşaldıldı", _sent.Note);
        Assert.Equal((5m, 1.5m), (_sent.Lines.Single(l => l.ProductId == 1).Quantity, _sent.Lines.Single(l => l.ProductId == 1).UnitPrice));
        Assert.Equal((2.5m, 0.4m), (_sent.Lines.Single(l => l.ProductId == 2).Quantity, _sent.Lines.Single(l => l.ProductId == 2).UnitPrice));   // kg: fraction ok, price from catalog
    }

    [Fact]
    public async Task The_same_product_on_several_rows_is_added_up_and_the_last_given_price_wins()
    {
        var r = await Import("SUD;2;1\nSUD;3\nSUD;1;2");

        Assert.Equal(1, r.Lines);
        var line = Assert.Single(_sent!.Lines);
        Assert.Equal((6m, 2m), (line.Quantity, line.UnitPrice));
    }

    [Fact]
    public async Task Tab_and_comma_separated_rows_and_a_header_and_a_byte_order_mark_are_read()
    {
        var r = await Import("﻿kod;miqdar\n\nSUD\t4\nKART,3\n");

        Assert.Equal((2, 0), (r.Lines, r.Skipped.Count));
        Assert.Equal(4m, _sent!.Lines.Single(l => l.ProductId == 1).Quantity);
        Assert.Equal(3m, _sent.Lines.Single(l => l.ProductId == 2).Quantity);
    }

    [Fact]
    public async Task Unusable_rows_are_skipped_with_their_line_number_and_the_good_ones_still_import()
    {
        var r = await Import("SUD;2\nNOPE;1\nSUD;0\nSUD;1.5\nTEL;1\nOLD;1\nFOR;1\nSUD;abc\n;3");

        Assert.Equal(1, r.Lines);
        Assert.Equal(2m, Assert.Single(_sent!.Lines).Quantity);
        Assert.Equal(8, r.Skipped.Count);
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 2:") && s.Contains("tapılmadı"));
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 3:") && s.Contains("0-dan böyük"));
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 4:") && s.Contains("tam olmalıdır"));
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 5:") && s.Contains("IMEI"));
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 6:"));      // inactive product
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 7:"));      // another company's product
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 8:") && s.Contains("oxunmadı"));
        Assert.Contains(r.Skipped, s => s.StartsWith("Sətir 9:") && s.Contains("tapılmadı"));   // no code
    }

    [Fact]
    public async Task When_no_row_is_usable_no_purchase_is_made()
    {
        var r = await Import("NOPE;1\nTEL;1");

        Assert.Null(r.Purchase);
        Assert.Equal((0, 2), (r.Lines, r.Skipped.Count));
        await _mediator.DidNotReceive().Send(Arg.Any<SaveStorePurchaseCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_negative_given_price_falls_back_to_the_catalog_price()
    {
        await Import("SUD;1;-3");

        Assert.Equal(1.2m, Assert.Single(_sent!.Lines).UnitPrice);
    }

    [Fact]
    public async Task The_invoice_number_is_passed_on()
    {
        await Import("SUD;1");

        Assert.Equal(" INV-9 ", _sent!.SupplierInvoiceNo);
    }
}
