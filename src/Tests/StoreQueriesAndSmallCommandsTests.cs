using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Returns.Commands.CreateStoreReturn;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Application.StoreMode.Trade.Commands.ConfirmStorePurchase;
using Application.StoreMode.Trade.Commands.ReverseStoreSupplierPayment;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Application.StoreMode.Trade.Dtos.Request;
using Application.StoreMode.WarehouseOps.Commands.ReceiveStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SaveStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.ShipStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Customers;
using Application.StoreMode.Fiscal;
using Application.StoreMode.Notifications;
using Application.StoreMode.Pricing;
using Application.StoreMode.Returns;
using Application.StoreMode.Sales;
using Application.StoreMode.Trade;
using Application.StoreMode.WarehouseOps;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.UnitOfWork;
using Xunit;

using Application.StoreMode.Cash;
using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Cash.Commands.SaveStoreExpenseItem;
using Application.StoreMode.Cash.Queries.GetStoreExpenseItems;
using Application.StoreMode.Cash.Queries.GetStoreShiftDocument;
using Application.StoreMode.Catalog.Queries.ExportStoreProducts;
using Application.StoreMode.Returns.Queries.FindStoreSaleForReturn;
using Application.StoreMode.Returns.Queries.GetStoreReturn;
using Application.StoreMode.Returns.Queries.SearchStoreReturns;
using Application.StoreMode.Sales.Queries.GetStoreSale;
using Application.StoreMode.Sales.Queries.SearchStoreSales;
using Application.StoreMode.Trade.Queries.GetStorePurchase;
using Application.StoreMode.Trade.Queries.SearchStorePurchases;
using Application.StoreMode.Trade.Commands.ReverseStoreCustomerPayment;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;
using Application.StoreMode.WarehouseOps.Queries.GetStoreTransfer;
using Application.StoreMode.WarehouseOps.Queries.GetStoreTransfers;
using Application.StoreMode.Sync.Queries.GetStoreSyncOperations;
using Application.StoreMode.Sync.Queries.PullStoreSync;

namespace Tests;

/// <summary>The read side and a few small commands of Store mode, on the real handlers and repositories (EF InMemory).</summary>
public class StoreQueriesAndSmallCommandsTests
{
    private const int Company = 1, Product = 1, Supplier = 1, Register = 1, WhA = 1, WhB = 2;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreRepository _store;
    private readonly StoreTradeRepository _trade;
    private readonly StoreCustomerRepository _customers;
    private readonly StoreWarehouseOpsRepository _ops;
    private readonly StoreAccessService _access;
    private readonly StoreSaleProcessor _saleProcessor;
    private readonly StoreReturnProcessor _returnProcessor;
    private readonly StorePricingService _pricing;
    private readonly UnitOfWork _uow;
    private readonly StoreSalesHandlers _sales;
    private readonly StoreReturnsHandlers _returns;
    private readonly StorePurchasesHandlers _purchases;
    private readonly StoreTransfersHandlers _transfers;

    public StoreQueriesAndSmallCommandsTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _db = new InMemoryAppDbContext(options);

        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _user.HasPermission(Arg.Any<string>()).Returns(true);

        _store = new StoreRepository(_db);
        _trade = new StoreTradeRepository(_db);
        _customers = new StoreCustomerRepository(_db);
        _ops = new StoreWarehouseOpsRepository(_db);
        var accessRepo = new StoreAccessRepository(_db);
        var identity = Substitute.For<IIdentityAdminService>();
        _uow = new UnitOfWork(_db);

        var approvals = new StoreApprovalService(_user, identity, _store, Substitute.For<IStaffCodeResolver>());
        _access = new StoreAccessService(accessRepo, _user);
        _pricing = new StorePricingService(new StorePricingRepository(_db), accessRepo, _user);
        var fiscal = new StoreFiscalService(Substitute.For<IStoreFiscalDevice>(), _store, NullLogger<StoreFiscalService>.Instance);
        _saleProcessor = new StoreSaleProcessor(_store, _customers, _trade, _user, approvals, new StoreBonusExpiryService(_customers, _store), fiscal, _access, _pricing);
        _returnProcessor = new StoreReturnProcessor(_store, _customers, _trade, _user, approvals, _access);
        var notifier = new StoreNotifier(identity, Substitute.For<INotificationService>(), _user, NullLogger<StoreNotifier>.Instance);

        _sales = new StoreSalesHandlers(_access, _store, _user, _uow, _saleProcessor, approvals, _customers, _trade, notifier, Substitute.For<ICompanySettingsRepository>());
        _returns = new StoreReturnsHandlers(_store, _user, _uow, _returnProcessor, _saleProcessor, _access);
        _purchases = new StorePurchasesHandlers(_trade, _store, _user, _uow, new StorePaymentService(_trade, _user), _access);
        _transfers = new StoreTransfersHandlers(_ops, _store, _user, _uow, notifier, _access);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = WhA, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.Warehouses.Add(new Warehouse { Id = WhB, CompanyId = Company, RestaurantId = 1, Name = "B" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = Register, CompanyId = Company, RestaurantId = 1, WarehouseId = WhA, Name = "K1" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = Register, RestaurantId = 1, CashierUserId = 7 });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = WhA, StoreProductId = Product, Quantity = 20 });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = Supplier, CompanyId = Company, Name = "Təchizatçı" });
        _db.SaveChanges();
    }

    private Task<StoreSaleResponse> Sell(decimal quantity) => _sales.Handle(new CreateStoreSaleCommand(new CreateStoreSaleRequest
    {
        OperationId = Guid.NewGuid(),
        StoreCashRegisterId = Register,
        Lines = { new CreateStoreSaleLineRequest { ProductId = Product, Quantity = quantity } },
        Payments = { new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Cash, Amount = quantity * 2m } },
    }), default);

    private Task<StoreTransferResponse> Draft(decimal quantity) => _transfers.Handle(new SaveStoreTransferCommand(null, new SaveStoreTransferRequest
    {
        FromWarehouseId = WhA,
        ToWarehouseId = WhB,
        Lines = { new SaveStoreTransferLineRequest { ProductId = Product, Quantity = quantity } },
    }), default);

    // ---- sales and returns ----

    [Fact]
    public async Task A_sale_is_read_by_id_and_a_missing_or_foreign_one_is_not_found()
    {
        var sale = await Sell(2);
        var handler = new GetStoreSaleQueryHandler(_access, _store, _user, _saleProcessor);

        Assert.Equal(sale.DocumentNo, (await handler.Handle(new GetStoreSaleQuery(sale.Id), default)).DocumentNo);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetStoreSaleQuery(999), default));

        _user.CompanyId.Returns(2);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new GetStoreSaleQuery(sale.Id), default));
    }

    [Fact]
    public async Task The_sales_list_filters_by_document_and_clamps_the_page_size()
    {
        var first = await Sell(1);
        await Sell(1);
        var handler = new SearchStoreSalesQueryHandler(_access, _store, _user);

        var all = await handler.Handle(new SearchStoreSalesQuery(null, null, null, null, null, 0, 1000), default);
        Assert.Equal(2, all.Total);
        Assert.Equal(2, all.Items.Count);
        Assert.All(all.Items, i => Assert.Equal(1, i.LineCount));

        var one = await handler.Handle(new SearchStoreSalesQuery(null, null, null, null, first.DocumentNo, 1, 25), default);
        Assert.Equal(first.Id, Assert.Single(one.Items).Id);

        var paged = await handler.Handle(new SearchStoreSalesQuery(null, null, null, null, null, 2, 1), default);
        Assert.Equal(2, paged.Total);
        Assert.Single(paged.Items);
    }

    [Fact]
    public async Task A_cancelled_sale_cannot_be_looked_up_for_return_and_an_unknown_receipt_is_not_found()
    {
        var sale = await Sell(1);
        var handler = new FindStoreSaleForReturnQueryHandler(_store, _user, _saleProcessor, _access);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new FindStoreSaleForReturnQuery("NOPE"), default));

        _db.StoreSales.Single(s => s.Id == sale.Id).Status = StoreSaleStatus.Cancelled;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new FindStoreSaleForReturnQuery(sale.DocumentNo), default));
    }

    [Fact]
    public async Task The_returnable_quantity_shrinks_after_a_return_and_the_receipt_number_is_trimmed()
    {
        var sale = await Sell(5);
        await _returns.Handle(new CreateStoreReturnCommand(new CreateStoreReturnRequest
        {
            OperationId = Guid.NewGuid(),
            StoreSaleId = sale.Id,
            Reason = "x",
            RefundMethod = StorePaymentMethod.Cash,
            Lines = { new CreateStoreReturnLineRequest { SaleLineId = sale.Lines[0].LineId, Quantity = 2, Condition = StoreReturnCondition.Sellable } },
        }), default);

        var result = await new FindStoreSaleForReturnQueryHandler(_store, _user, _saleProcessor, _access)
            .Handle(new FindStoreSaleForReturnQuery("  " + sale.DocumentNo + " "), default);

        var line = Assert.Single(result.Lines);
        Assert.Equal((5m, 2m, 3m, 2m), (line.SoldQuantity, line.ReturnedQuantity, line.ReturnableQuantity, line.UnitAmount));
    }

    [Fact]
    public async Task A_return_is_read_by_id_and_listed()
    {
        var sale = await Sell(3);
        var created = await _returns.Handle(new CreateStoreReturnCommand(new CreateStoreReturnRequest
        {
            OperationId = Guid.NewGuid(),
            StoreSaleId = sale.Id,
            Reason = "x",
            RefundMethod = StorePaymentMethod.Cash,
            Lines = { new CreateStoreReturnLineRequest { SaleLineId = sale.Lines[0].LineId, Quantity = 1, Condition = StoreReturnCondition.Sellable } },
        }), default);

        var get = new GetStoreReturnQueryHandler(_store, _user, _returnProcessor);
        Assert.Equal(created.DocumentNo, (await get.Handle(new GetStoreReturnQuery(created.Id), default)).DocumentNo);
        await Assert.ThrowsAsync<NotFoundException>(() => get.Handle(new GetStoreReturnQuery(999), default));

        var list = await new SearchStoreReturnsQueryHandler(_store, _user, _returnProcessor, _access).Handle(new SearchStoreReturnsQuery(null, null), default);
        Assert.Equal(created.Id, Assert.Single(list).Id);
    }

    // ---- purchases ----

    [Fact]
    public async Task Purchases_are_listed_with_what_is_paid_and_still_owed_and_read_by_id()
    {
        var draft = await _purchases.Handle(new SaveStorePurchaseCommand(null, new SaveStorePurchaseRequest
        {
            SupplierId = Supplier,
            WarehouseId = WhA,
            Lines = { new SaveStorePurchaseLineRequest { ProductId = Product, Quantity = 10, UnitPrice = 1m } },
        }), default);
        await _purchases.Handle(new ConfirmStorePurchaseCommand(draft.Id, new ConfirmStorePurchaseRequest { Payment = new ConfirmPurchasePayment { Amount = 4m } }), default);

        var page = await new SearchStorePurchasesQueryHandler(_trade, _store, _user, _access)
            .Handle(new SearchStorePurchasesQuery(null, null, null, null, null, 1, 25), default);

        var row = Assert.Single(page.Items);
        Assert.Equal((10m, 4m, 6m), (row.Total, row.Paid, row.Outstanding));
        Assert.Equal("Təchizatçı", row.SupplierName);

        var get = new GetStorePurchaseQueryHandler(_trade, _store, _user, _access);
        Assert.Equal(draft.Id, (await get.Handle(new GetStorePurchaseQuery(draft.Id), default)).Id);
        await Assert.ThrowsAsync<NotFoundException>(() => get.Handle(new GetStorePurchaseQuery(999), default));
    }

    [Fact]
    public async Task A_draft_purchase_shows_nothing_outstanding()
    {
        await _purchases.Handle(new SaveStorePurchaseCommand(null, new SaveStorePurchaseRequest
        {
            SupplierId = Supplier,
            WarehouseId = WhA,
            Lines = { new SaveStorePurchaseLineRequest { ProductId = Product, Quantity = 3, UnitPrice = 1m } },
        }), default);

        var page = await new SearchStorePurchasesQueryHandler(_trade, _store, _user, _access)
            .Handle(new SearchStorePurchasesQuery(null, StorePurchaseStatus.Draft, null, null, null, 1, 25), default);

        Assert.Equal(0m, Assert.Single(page.Items).Outstanding);
    }

    // ---- transfers ----

    [Fact]
    public async Task A_draft_or_submitted_transfer_can_be_cancelled_but_not_twice_or_after_shipping()
    {
        var cancel = new CancelStoreTransferCommandHandler(_ops, _store, _user, _access);

        var draft = await Draft(2);
        var cancelled = await cancel.Handle(new CancelStoreTransferCommand(draft.Id), default);
        Assert.Equal(StoreTransferStatus.Cancelled, cancelled.Status);
        await Assert.ThrowsAsync<BadRequestException>(() => cancel.Handle(new CancelStoreTransferCommand(draft.Id), default));

        var shipped = await Draft(2);
        await _transfers.Handle(new SubmitStoreTransferCommand(shipped.Id), default);
        await _transfers.Handle(new ShipStoreTransferCommand(shipped.Id), default);
        await Assert.ThrowsAsync<BadRequestException>(() => cancel.Handle(new CancelStoreTransferCommand(shipped.Id), default));

        await Assert.ThrowsAsync<NotFoundException>(() => cancel.Handle(new CancelStoreTransferCommand(999), default));
    }

    [Fact]
    public async Task Transfers_are_read_by_id_and_filtered_by_status_and_warehouse()
    {
        var a = await Draft(1);
        var b = await Draft(1);
        await _transfers.Handle(new CancelStoreTransferCommand(b.Id), default);

        var get = new GetStoreTransferQueryHandler(_ops, _store, _user, _access);
        Assert.Equal(a.Id, (await get.Handle(new GetStoreTransferQuery(a.Id), default)).Id);
        await Assert.ThrowsAsync<NotFoundException>(() => get.Handle(new GetStoreTransferQuery(999), default));

        var list = new GetStoreTransfersQueryHandler(_ops, _store, _user, _access);
        Assert.Equal(2, (await list.Handle(new GetStoreTransfersQuery(null, null, null, null), default)).Count);
        Assert.Equal(b.Id, Assert.Single(await list.Handle(new GetStoreTransfersQuery(StoreTransferStatus.Cancelled, null, null, null), default)).Id);
        Assert.Equal(2, (await list.Handle(new GetStoreTransfersQuery(null, WhB, null, null), default)).Count);
        Assert.Empty(await list.Handle(new GetStoreTransfersQuery(null, 99, null, null), default));
    }

    // ---- customer payment reversal ----

    private StoreCustomerPayment CustomerPayment(bool shiftOpen = true, bool reversed = false)
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = Company, Code = "C1", Name = "Əli" });
        if (!shiftOpen)
            _db.StoreCashShifts.Single().Status = StoreShiftStatus.Closed;
        var payment = new StoreCustomerPayment
        {
            CompanyId = Company, DocumentNo = "P-1", StoreCustomerId = 1, Amount = 30m, StoreCashShiftId = 1,
            ReversedAtUtc = reversed ? DateTime.UtcNow : null
        };
        _db.StoreCustomerPayments.Add(payment);
        _db.SaveChanges();
        return payment;
    }

    private ReverseStoreCustomerPaymentCommandHandler Reverser(MediatR.IMediator? mediator = null) =>
        new(_customers, _trade, _store, _user, _uow, mediator ?? Substitute.For<MediatR.IMediator>());

    [Fact]
    public async Task Reversing_a_customer_payment_needs_a_reason()
    {
        var p = CustomerPayment();
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Reverser().Handle(new ReverseStoreCustomerPaymentCommand(p.Id, new ReverseStorePaymentRequest { Reason = "  " }), default));
    }

    [Fact]
    public async Task Reversing_a_customer_payment_restores_the_debt_once_and_only_in_an_open_shift()
    {
        var p = CustomerPayment();
        await Reverser().Handle(new ReverseStoreCustomerPaymentCommand(p.Id, new ReverseStorePaymentRequest { Reason = "səhv" }), default);

        var saved = _db.StoreCustomerPayments.AsNoTracking().Single();
        Assert.NotNull(saved.ReversedAtUtc);
        Assert.Equal("səhv", saved.ReverseReason);
        Assert.Equal(30m, await _trade.GetLedgerBalanceAsync(Company, StoreLedgerPartyType.Customer, 1, default));
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Reverser().Handle(new ReverseStoreCustomerPaymentCommand(p.Id, new ReverseStorePaymentRequest { Reason = "yenə" }), default));
    }

    [Fact]
    public async Task A_payment_of_a_closed_shift_or_another_company_cannot_be_reversed()
    {
        var closed = CustomerPayment(shiftOpen: false);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            Reverser().Handle(new ReverseStoreCustomerPaymentCommand(closed.Id, new ReverseStorePaymentRequest { Reason = "x" }), default));

        _user.CompanyId.Returns(2);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            Reverser().Handle(new ReverseStoreCustomerPaymentCommand(closed.Id, new ReverseStorePaymentRequest { Reason = "x" }), default));
    }

    // ---- expense items ----

    [Fact]
    public async Task Expense_items_are_created_trimmed_unique_and_renamed()
    {
        var save = new SaveStoreExpenseItemCommandHandler(new StoreExpenseRepository(_db), _user);
        var created = await save.Handle(new SaveStoreExpenseItemCommand(null, new SaveStoreExpenseItemRequest { Name = "  Maaş  ", IsActive = true }), default);
        Assert.Equal("Maaş", created.Name);

        await Assert.ThrowsAsync<BadRequestException>(() => save.Handle(new SaveStoreExpenseItemCommand(null, new SaveStoreExpenseItemRequest { Name = "Maaş" }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => save.Handle(new SaveStoreExpenseItemCommand(null, new SaveStoreExpenseItemRequest { Name = "  " }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => save.Handle(new SaveStoreExpenseItemCommand(null, new SaveStoreExpenseItemRequest { Name = new string('x', 101) }), default));
        await Assert.ThrowsAsync<NotFoundException>(() => save.Handle(new SaveStoreExpenseItemCommand(999, new SaveStoreExpenseItemRequest { Name = "Yeni" }), default));

        var renamed = await save.Handle(new SaveStoreExpenseItemCommand(created.Id, new SaveStoreExpenseItemRequest { Name = "Maaş", IsActive = false }), default);
        Assert.False(renamed.IsActive);

        var list = new GetStoreExpenseItemsQueryHandler(new StoreExpenseRepository(_db), _user);
        Assert.Empty(await list.Handle(new GetStoreExpenseItemsQuery(false), default));
        Assert.Single(await list.Handle(new GetStoreExpenseItemsQuery(true), default));
    }

    // ---- product export ----

    [Fact]
    public async Task The_product_export_quotes_cells_and_defuses_formulas()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "=SUM(A1)", Sku = "a;b", SalePrice = 1.5m, Unit = UnitOfMeasure.Kg, IsActive = false });
        _db.SaveChanges();

        var csv = await new ExportStoreProductsQueryHandler(_store, _user).Handle(new ExportStoreProductsQuery(), default);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();

        Assert.Equal(ExportStoreProductsQueryHandler.Header, lines[0]);
        Assert.Equal(3, lines.Count);
        var formula = lines.Single(l => l.StartsWith("'=SUM"));
        Assert.Contains("\"a;b\"", formula);
        Assert.Contains(";kq;", formula);
        Assert.EndsWith(";0;0", formula);
    }

    // ---- shift document ----

    private GetStoreShiftDocumentQueryHandler ShiftDocument()
    {
        var mediator = Substitute.For<MediatR.IMediator>();
        mediator.Send(Arg.Any<Application.StoreMode.Cash.Queries.GetStoreShiftReport.GetStoreShiftReportQuery>(), Arg.Any<CancellationToken>())
            .Returns(new StoreShiftReportResponse());
        return new GetStoreShiftDocumentQueryHandler(_store, _user, mediator, _access);
    }

    [Fact]
    public async Task The_shift_document_totals_sold_and_returned_goods_per_product()
    {
        var sale = await Sell(5);
        await _returns.Handle(new CreateStoreReturnCommand(new CreateStoreReturnRequest
        {
            OperationId = Guid.NewGuid(),
            StoreSaleId = sale.Id,
            Reason = "x",
            RefundMethod = StorePaymentMethod.Cash,
            Lines = { new CreateStoreReturnLineRequest { SaleLineId = sale.Lines[0].LineId, Quantity = 2, Condition = StoreReturnCondition.Sellable } },
        }), default);

        var doc = await ShiftDocument().Handle(new GetStoreShiftDocumentQuery(1), default);

        Assert.Equal("NV-000001", doc.Code);
        var row = Assert.Single(doc.Products);
        Assert.Equal((5m, 10m, 2m, 4m), (row.SoldQuantity, row.SoldAmount, row.ReturnedQuantity, row.ReturnedAmount));
        Assert.Equal(1, doc.ProductKinds);
        Assert.Equal(5m, doc.SoldQuantity);
        Assert.Equal(2m, doc.ReturnedQuantity);
        Assert.Single(doc.Sales);
        Assert.Single(doc.Returns);
    }

    [Fact]
    public async Task A_cancelled_sale_is_listed_but_not_counted_in_the_product_totals()
    {
        var sale = await Sell(3);
        _db.StoreSales.Single(s => s.Id == sale.Id).Status = StoreSaleStatus.Cancelled;
        _db.SaveChanges();

        var doc = await ShiftDocument().Handle(new GetStoreShiftDocumentQuery(1), default);

        Assert.Empty(doc.Products);
        Assert.Equal(StoreSaleStatus.Cancelled, Assert.Single(doc.Sales).Status);
    }

    [Fact]
    public async Task The_shift_document_of_an_unknown_or_foreign_shift_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => ShiftDocument().Handle(new GetStoreShiftDocumentQuery(99), default));
        _user.CompanyId.Returns(2);
        await Assert.ThrowsAsync<NotFoundException>(() => ShiftDocument().Handle(new GetStoreShiftDocumentQuery(1), default));
    }

    // ---- sync ----

    [Fact]
    public async Task A_pull_returns_the_settings_and_the_active_products()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Passiv", SalePrice = 1m, IsActive = false });
        _db.SaveChanges();

        var result = await new PullStoreSyncQueryHandler(_store, _user, _pricing).Handle(new PullStoreSyncQuery(WhA), default);

        Assert.Equal("Süd", Assert.Single(result.Products).Name);
        Assert.NotNull(result.Settings);
    }

    [Fact]
    public async Task The_sync_log_is_empty_for_a_new_company_and_ignores_a_blank_device_filter()
    {
        var handler = new GetStoreSyncOperationsQueryHandler(new StoreSyncRepository(_db), _user);
        Assert.Empty(await handler.Handle(new GetStoreSyncOperationsQuery(null, "  "), default));
    }
}
