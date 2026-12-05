using API.Controllers;
using Application.AuditLogs.Dtos.Request;
using Application.AuditLogs.Dtos.Response;
using Application.AuditLogs.Queries.GetPage;
using Application.Common.Responce;
using Application.Order.Models;
using Application.Order.Queries.GetAllOrders;
using Application.Order.Queries.GetOrdersPage;
using Application.Orders.Dtos;
using Application.StockMovements.Dtos.Response;
using Application.StockMovements.Queries.SearchStockMovements;
using Application.StockMovements.Queries.SearchStockMovementsPage;
using Application.WarehouseStock.Dtos.Response;
using Application.WarehouseStock.Queries.SearchDocumentsPage;
using Domain.Enums;
using FooderaERP.Api.Controllers;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>
/// The controllers are thin: they turn the query string into a MediatR request and the result into 200 or 400. These tests call the actions
/// directly with a mocked mediator and check exactly the request that goes in and the status that comes out.
/// </summary>
public class PagedEndpointControllerTests
{
    private static readonly DateTime From = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

    private readonly IMediator _mediator = Substitute.For<IMediator>();

    // ---- stock movements ----

    [Fact]
    public async Task The_movements_search_passes_the_company_the_text_and_the_start_moment()
    {
        SearchStockMovementsQuery? sent = null;
        _mediator.Send(Arg.Do<SearchStockMovementsQuery>(q => sent = q), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<List<StockMovementListItemResponse>>.Ok(new()));

        var result = await new StockMovementsController(_mediator).Search(3, "süd", From);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(new SearchStockMovementsQuery(3, "süd", From), sent);
    }

    [Fact]
    public async Task The_movements_page_passes_every_filter_and_answers_200()
    {
        SearchStockMovementsPageQuery? sent = null;
        var page = new PagedResponse<StockMovementListItemResponse> { TotalCount = 40, Page = 2, PageSize = 10 };
        _mediator.Send(Arg.Do<SearchStockMovementsPageQuery>(q => sent = q), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<PagedResponse<StockMovementListItemResponse>>.Ok(page));

        var result = await new StockMovementsController(_mediator).SearchPage(3, "süd", From, To, 2, 10);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(page, ((BaseResponse<PagedResponse<StockMovementListItemResponse>>)ok.Value!).Data);
        Assert.Equal(new SearchStockMovementsPageQuery(3, "süd", From, To, 2, 10), sent);
    }

    [Fact]
    public async Task The_movements_page_defaults_to_the_first_page_of_the_default_size()
    {
        SearchStockMovementsPageQuery? sent = null;
        _mediator.Send(Arg.Do<SearchStockMovementsPageQuery>(q => sent = q), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<PagedResponse<StockMovementListItemResponse>>.Ok(new()));

        await new StockMovementsController(_mediator).SearchPage(1, null, null, null);

        Assert.Equal((1, PageRequest.DefaultPageSize), (sent!.Page, sent.PageSize));
    }

    [Fact]
    public async Task A_failed_movements_page_answers_400_with_the_response()
    {
        var failure = BaseResponse<PagedResponse<StockMovementListItemResponse>>.Fail("xəta");
        _mediator.Send(Arg.Any<SearchStockMovementsPageQuery>(), Arg.Any<CancellationToken>()).Returns(failure);

        var result = await new StockMovementsController(_mediator).SearchPage(1, null, null, null);

        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Same(failure, bad.Value);
    }

    // ---- warehouse documents ----

    [Fact]
    public async Task The_documents_page_passes_the_warehouse_the_dates_and_the_page()
    {
        SearchWarehouseStockDocumentsPageQuery? sent = null;
        _mediator.Send(Arg.Do<SearchWarehouseStockDocumentsPageQuery>(q => sent = q), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>.Ok(new()));

        var result = await new WarehouseStockController(_mediator).SearchPage(4, "wsd", 7, From, To, 3, 25);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(new SearchWarehouseStockDocumentsPageQuery(4, "wsd", 7, From, To, 3, 25), sent);
    }

    [Fact]
    public async Task A_failed_documents_page_answers_400()
    {
        _mediator.Send(Arg.Any<SearchWarehouseStockDocumentsPageQuery>(), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<PagedResponse<WarehouseStockDocumentSummaryResponse>>.Fail("xəta"));

        var result = await new WarehouseStockController(_mediator).SearchPage(4, null, null, null, null);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    // ---- audit log ----

    [Fact]
    public async Task The_audit_page_passes_the_whole_filter_and_answers_200_or_400()
    {
        AuditLogPageFilter? sent = null;
        _mediator.Send(Arg.Do<GetAuditLogPageQuery>(q => sent = q.Filter), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<AuditLogPageResponse>.Ok(new AuditLogPageResponse()));
        var controller = new AuditLogsController(_mediator, NullLogger<AuditLogsController>.Instance);
        var filter = new AuditLogPageFilter { User = "əli", Page = 2, PageSize = 25, OldestFirst = true };

        Assert.IsType<OkObjectResult>((await controller.GetPage(filter)).Result);
        Assert.Same(filter, sent);

        _mediator.Send(Arg.Any<GetAuditLogPageQuery>(), Arg.Any<CancellationToken>())
            .Returns(BaseResponse<AuditLogPageResponse>.Fail("xəta"));
        Assert.IsType<BadRequestObjectResult>((await controller.GetPage(filter)).Result);
    }

    // ---- orders ----

    [Fact]
    public async Task The_orders_page_builds_the_filter_the_range_and_the_page()
    {
        GetOrdersPageQuery? sent = null;
        var page = new PagedResponse<OrderResponse> { TotalCount = 99, Page = 3, PageSize = 20 };
        _mediator.Send(Arg.Do<GetOrdersPageQuery>(q => sent = q), Arg.Any<CancellationToken>()).Returns(page);

        var result = await new OrdersController(_mediator).GetPage(
            new[] { OrderStatus.Open, OrderStatus.Served }, restaurantId: 5, fromUtc: From, toUtc: To, page: 3, pageSize: 20);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(page, ok.Value);
        Assert.Equal(new[] { OrderStatus.Open, OrderStatus.Served }, sent!.Filter!.Statuses);
        Assert.Equal(5, sent.Filter.RestaurantId);
        Assert.Equal((From, To, 3, 20), (sent.OpenedFromUtc, sent.OpenedToUtc, sent.Page, sent.PageSize));
    }

    private async Task<OrderListFilter> SentFilter(Func<OrdersController, Task> call)
    {
        OrderListFilter? filter = null;
        _mediator.Send(Arg.Do<GetAllOrdersQuery>(q => filter = q.Filter), Arg.Any<CancellationToken>()).Returns(new List<OrderResponse>());
        await call(new OrdersController(_mediator));
        return filter!;
    }

    [Fact]
    public async Task The_plain_orders_list_with_no_parameters_asks_for_everything()
    {
        var filter = await SentFilter(c => c.GetAll(null, null, null, null, null, null, null));

        Assert.Null(filter.Statuses);
        Assert.False(filter.ExcludeFinished);
        Assert.Null(filter.RestaurantId);
        Assert.Null(filter.OpenedFromUtc);
        Assert.Null(filter.PaidFromUtc);
    }

    [Fact]
    public async Task The_live_orders_of_a_branch_become_exclude_finished_and_the_branch()
    {
        var filter = await SentFilter(c => c.GetAll(null, null, null, null, null, null, restaurantId: 4, activeOnly: true));

        Assert.True(filter.ExcludeFinished);
        Assert.Equal(4, filter.RestaurantId);
    }

    [Fact]
    public async Task The_opened_and_paid_ranges_reach_the_filter_as_they_are()
    {
        var filter = await SentFilter(c => c.GetAll(
            new[] { OrderStatus.Paid }, null, null, null, null, null,
            restaurantId: null, activeOnly: false, openedFromUtc: From, openedToUtc: To, paidFromUtc: From.AddDays(1), paidToUtc: To.AddDays(1)));

        Assert.Equal(new[] { OrderStatus.Paid }, filter.Statuses);
        Assert.Equal((From, To), (filter.OpenedFromUtc, filter.OpenedToUtc));
        Assert.Equal((From.AddDays(1), To.AddDays(1)), (filter.PaidFromUtc, filter.PaidToUtc));
    }

    [Fact]
    public async Task The_period_the_old_screens_send_still_reaches_the_filter()
    {
        var filter = await SentFilter(c => c.GetAll(null, ReportPeriod.Today, From.Date, To.Date, TimeSpan.FromHours(6), TimeSpan.FromHours(22), null));

        Assert.Equal(ReportPeriod.Today, filter.Period);
        Assert.Equal((From.Date, To.Date), (filter.From, filter.To));
        Assert.Equal((TimeSpan.FromHours(6), TimeSpan.FromHours(22)), (filter.FromTime, filter.ToTime));
    }
}
