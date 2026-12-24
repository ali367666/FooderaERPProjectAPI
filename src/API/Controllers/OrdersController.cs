using Application.Orders.Dtos.Response;
using Application.Orders.Queries.GetOrderCards;
using Application.Order.Models;
using Application.Order.Queries.GetAllOrders;
using Application.Order.Dtos.Request;
using Application.Order.Commands.Serve;
using Application.Discounts.Commands.ApplyToOrder;
using Application.Discounts.Commands.RemoveFromOrder;
using Application.OrderLines.Commands.Add;
using Application.Orders.Commands.Pay;
using Application.Orders.Dtos.Request;
using Application.Orders.Commands.Cancel;
using Application.OrderLines.Commands.Delete;
using Application.OrderLines.Commands.SetHold;
using Application.OrderLines.Commands.TimeBased;
using Application.OrderLines.Commands.Update;
using Application.Orders.Commands.Create;
using Application.Orders.Commands.Delete;
using Application.Orders.Commands.DiscardEmpty;
using Application.Orders.Commands.SetCounterparty;
using Application.Orders.Commands.SetOrderHold;
using Application.Orders.Commands.SetBanquet;
using Application.Orders.Commands.SetDeliveryDriver;
using Application.Orders.Commands.PrintKitchenTicket;
using Application.Orders.Commands.PrintCancellations;
using Application.Orders.Commands.Bill;
using Application.Orders.Commands.Start;
using Application.Orders.Commands.Submit;
using Application.Orders.Commands.Update;
using Application.Orders.Commands.MoveTable;
using Application.Discounts.Commands.SetManual;
using Application.Orders.Commands.PayPart;
using Application.Orders.Commands.SetServiceCharge;
using Application.Orders.Commands.ReassignWaiter;
using Application.Orders.Queries.GetPayments;
using Application.Orders.Commands.TableRental;
using Application.Orders.Dtos;
using Application.Orders.Queries.GetAll;
using Application.Orders.Queries.GetById;
using Application.Orders.Queries.GetReceipt;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Domain.Constants;
using Domain.Enums;

namespace FooderaERP.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IMediator _mediator;

    public OrdersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [Authorize(Policy = AppPermissions.OrdersCreate)]
    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create([FromBody] CreateOrderRequest request)
    {
        var result = await _mediator.Send(new CreateOrderCommand(request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersUpdate)]
    [HttpPut]
    public async Task<ActionResult<OrderResponse>> Update([FromBody] UpdateOrderRequest request)
    {
        var result = await _mediator.Send(new UpdateOrderCommand(request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PosDeleteReceipt)]
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<string>> Delete(int id, [FromQuery] string? reason, [FromQuery] string? note)
    {
        var result = await _mediator.Send(new DeleteOrderCommand(id, reason, note));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/counterparty")]
    public async Task<ActionResult<OrderResponse>> SetCounterparty(int id, [FromQuery] int? counterpartyId)
    {
        var result = await _mediator.Send(new SetOrderCounterpartyCommand(id, counterpartyId));
        return Ok(result);
    }

    /// <summary>Prints the cancellation slips (kitchen station and cashier) of products cancelled after they were sent.</summary>
    [Authorize(Policy = AppPermissions.PrinterPrint)]
    [HttpPost("{id:int}/print-cancellations")]
    public async Task<ActionResult<CancellationSlipResult>> PrintCancellations(int id)
    {
        var result = await _mediator.Send(new PrintOrderCancellationsCommand(id));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PrinterPrint)]
    [HttpPost("{id:int}/print-kitchen")]
    public async Task<ActionResult<int>> PrintKitchenTicket(int id, [FromQuery] int printerId, [FromQuery] string? pin)
    {
        var result = await _mediator.Send(new PrintKitchenTicketCommand(id, printerId, pin));
        return Ok(result);
    }

    /// <summary>
    /// Switches the order to the banquet menu (<c>banquet=true</c>) or back. Allowed only while the
    /// order has no products; a banquet order sells banquet-menu products at banquet prices only.
    /// </summary>
    [Authorize(Policy = AppPermissions.OrdersAdd)]
    [HttpPut("{id:int}/banquet")]
    public async Task<ActionResult<OrderResponse>> SetBanquet(int id, [FromQuery] bool banquet = true)
    {
        var result = await _mediator.Send(new SetOrderBanquetCommand(id, banquet));
        return Ok(result);
    }

    /// <summary>"Marş" — releases holds and tells the kitchen to prepare the order now.</summary>
    [Authorize(Policy = AppPermissions.PrinterPrint)]
    [HttpPost("{id:int}/mars")]
    public async Task<ActionResult<int>> SendMars(int id)
    {
        var result = await _mediator.Send(new SendMarsCommand(id));
        return Ok(result);
    }

    /// <summary>Customer bill printed before payment; locks the order when LockOrderAfterBill is on.</summary>
    [Authorize(Policy = AppPermissions.PosPrintReceipt)]
    [HttpPost("{id:int}/bill-printed")]
    public async Task<ActionResult<bool>> MarkBillPrinted(int id, [FromQuery] bool final = false)
    {
        var result = await _mediator.Send(new MarkBillPrintedCommand(id, final));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PosUnlockBill)]
    [HttpPost("{id:int}/unlock-bill")]
    public async Task<IActionResult> UnlockBill(int id)
    {
        await _mediator.Send(new UnlockBillCommand(id));
        return NoContent();
    }

    [Authorize(Policy = AppPermissions.OrdersCreate)]
    [HttpPost("{id:int}/discard-empty")]
    public async Task<IActionResult> DiscardEmpty(int id)
    {
        await _mediator.Send(new DiscardEmptyOrderCommand(id));
        return NoContent();
    }
    [Authorize(Policy = AppPermissions.OrdersAdd)]
    [HttpPost("lines")]
    public async Task<ActionResult<OrderResponse>> AddLine([FromBody] AddOrderLineRequest request)
    {
        var result = await _mediator.Send(new AddOrderLineCommand(request));
        return Ok(result);
    }
    [Authorize(Policy = API.Extensions.AuthorizationExtensions.LineEditPolicy)]
    [HttpPut("lines")]
    public async Task<ActionResult<OrderResponse>> UpdateLine([FromBody] UpdateOrderLineRequest request)
    {
        var result = await _mediator.Send(new UpdateOrderLineCommand(request));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("lines/{id:int}/hold")]
    public async Task<ActionResult<OrderResponse>> SetLineHold(int id, [FromQuery] int? holdMinutes)
    {
        var result = await _mediator.Send(new SetOrderLineHoldCommand(id, holdMinutes));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/hold")]
    public async Task<ActionResult<OrderResponse>> SetOrderHold(int id, [FromQuery] bool hold)
    {
        var result = await _mediator.Send(new SetOrderHoldCommand(id, hold));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/delivery-driver")]
    public async Task<ActionResult<OrderResponse>> SetDeliveryDriver(int id, [FromQuery] int? driverEmployeeId)
    {
        var result = await _mediator.Send(new SetOrderDeliveryDriverCommand(id, driverEmployeeId));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("lines/{id:int}/start-timer")]
    public async Task<ActionResult<OrderResponse>> StartTimeBasedLine(int id)
    {
        var result = await _mediator.Send(new StartTimeBasedLineCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("lines/{id:int}/stop-timer")]
    public async Task<ActionResult<OrderResponse>> StopTimeBasedLine(int id)
    {
        var result = await _mediator.Send(new StopTimeBasedLineCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = API.Extensions.AuthorizationExtensions.LineRemovePolicy)]
    [HttpDelete("lines/{id}")]
    public async Task<ActionResult<OrderResponse>> DeleteLine(int id, [FromQuery] string? reason, [FromQuery] string? note)
    {
        var result = await _mediator.Send(new DeleteOrderLineCommand(id, reason, note));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/start-rental")]
    public async Task<ActionResult<OrderResponse>> StartTableRental(int id)
    {
        var result = await _mediator.Send(new StartTableRentalCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/stop-rental")]
    public async Task<ActionResult<OrderResponse>> StopTableRental(int id)
    {
        var result = await _mediator.Send(new StopTableRentalCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/pause-rental")]
    public async Task<ActionResult<OrderResponse>> PauseTableRental(int id)
    {
        var result = await _mediator.Send(new PauseTableRentalCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.PosEditProductInSale)]
    [HttpPut("{id:int}/resume-rental")]
    public async Task<ActionResult<OrderResponse>> ResumeTableRental(int id)
    {
        var result = await _mediator.Send(new ResumeTableRentalCommand(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderResponse>> GetById(int id)
    {
        var result = await _mediator.Send(new GetOrderByIdQuery(id));
        return Ok(result);
    }
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet]
    public async Task<ActionResult<List<OrderResponse>>> GetAll(
        [FromQuery] Domain.Enums.OrderStatus[]? status,
        [FromQuery] Domain.Enums.ReportPeriod? period,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] TimeSpan? fromTime,
        [FromQuery] TimeSpan? toTime,
        [FromQuery] int? restaurantId,
        [FromQuery] bool activeOnly = false,
        [FromQuery] DateTime? openedFromUtc = null,
        [FromQuery] DateTime? openedToUtc = null,
        [FromQuery] DateTime? paidFromUtc = null,
        [FromQuery] DateTime? paidToUtc = null)
    {
        // The screens that only need the live orders (POS, table map) ask for activeOnly + their branch, so the history stays in the database.
        var result = await _mediator.Send(new GetAllOrdersQuery(new OrderListFilter(
            Statuses: status, RestaurantId: restaurantId, ExcludeFinished: activeOnly,
            Period: period, From: from, To: to, FromTime: fromTime, ToTime: toTime,
            PaidFromUtc: paidFromUtc, PaidToUtc: paidToUtc, OpenedFromUtc: openedFromUtc, OpenedToUtc: openedToUtc)));
        return Ok(result);
    }


    /// <summary>One page of the order list, newest first. <c>fromUtc</c> / <c>toUtc</c> keep the orders opened inside that range.</summary>
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("paged")]
    public async Task<ActionResult<Application.Common.Responce.PagedResponse<OrderResponse>>> GetPage(
        [FromQuery] Domain.Enums.OrderStatus[]? status,
        [FromQuery] int? restaurantId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Application.Common.Responce.PageRequest.DefaultPageSize)
    {
        var filter = new OrderListFilter(Statuses: status, RestaurantId: restaurantId);
        return Ok(await _mediator.Send(new Application.Order.Queries.GetOrdersPage.GetOrdersPageQuery(filter, fromUtc, toUtc, page, pageSize)));
    }

    [Authorize(Policy = AppPermissions.ReceiptView)]
    [HttpGet("receipts")]
    public async Task<ActionResult<Application.Orders.Dtos.Response.ReceiptListResponse>> GetReceipts(
        [FromQuery] Domain.Enums.ReportPeriod? period,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int? restaurantId,
        [FromQuery] TimeSpan? fromTime,
        [FromQuery] TimeSpan? toTime)
    {
        var result = await _mediator.Send(new Application.Orders.Queries.Receipts.GetReceiptsQuery(period, from, to, restaurantId, fromTime, toTime));
        return Ok(result);
    }

    /// <summary>Corrects the payment method (cash / card) of a paid receipt. Needs Receipt.EditPayment and the company's receipt-edit switch (SuperAdmin).</summary>
    [Authorize(Policy = AppPermissions.ReceiptEditPayment)]
    [HttpPut("{id:int}/receipt/payment")]
    public async Task<ActionResult<Application.Orders.Dtos.Response.ReceiptEditResponse>> ChangeReceiptPayment(
        int id, [FromBody] Application.Orders.Dtos.Request.ChangeReceiptPaymentRequest request)
        => Ok(await _mediator.Send(new Application.Orders.Commands.ChangeReceiptPayment.ChangeReceiptPaymentCommand(id, request)));

    
    [Authorize(Policy = AppPermissions.ReceiptEditItems)]
    [HttpPut("{id:int}/receipt/lines/{lineId:int}")]
    public async Task<ActionResult<Application.Orders.Dtos.Response.ReceiptEditResponse>> EditReceiptLine(
        int id, int lineId, [FromBody] Application.Orders.Dtos.Request.EditReceiptLineRequest request)
        => Ok(await _mediator.Send(new Application.Orders.Commands.EditReceiptLine.EditReceiptLineCommand(id, lineId, request)));

    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("sales-documents")]
    public async Task<ActionResult<Application.Order.Dtos.Response.SalesDocumentsResponse>> GetSalesDocuments(
        [FromQuery] Application.Order.Dtos.Request.SalesDocumentsRequest request, CancellationToken cancellationToken)
        => Ok(await _mediator.Send(new Application.Order.Queries.GetSalesDocuments.GetSalesDocumentsQuery(request), cancellationToken));

    /// <summary>The same filtered list as a CSV file.</summary>
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("sales-documents/export")]
    public async Task<IActionResult> ExportSalesDocuments(
        [FromQuery] Application.Order.Dtos.Request.SalesDocumentsRequest request, CancellationToken cancellationToken)
    {
        var file = await _mediator.Send(new Application.Order.Queries.ExportSalesDocuments.ExportSalesDocumentsQuery(request), cancellationToken);
        return File(file, "text/csv; charset=utf-8", "satis-senedleri.csv");
    }

    /// <summary>Sends a paid receipt to the given e-mail address.</summary>
    [Authorize(Policy = AppPermissions.ReceiptPrint)]
    [HttpPost("{id:int}/receipt/email")]
    public async Task<IActionResult> EmailReceipt(
        int id, [FromBody] Application.Order.Dtos.Request.SendReceiptEmailRequest request, CancellationToken cancellationToken)
    {
        await _mediator.Send(new Application.Orders.Commands.EmailReceipt.SendReceiptEmailCommand(id, request), cancellationToken);
        return NoContent();
    }

    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("active")]
    public async Task<ActionResult<List<OrderResponse>>> GetActive()
    {
        var result = await _mediator.Send(new GetAllOrdersQuery(new OrderListFilter(Statuses: new[]
        {
            Domain.Enums.OrderStatus.Draft,
            Domain.Enums.OrderStatus.Open
        })));
        return Ok(result);
    }

    // Unpaid "Tez satış" (take-away) orders, optionally for one restaurant - the POS take-away screen needs nothing else.
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("take-away/active")]
    public async Task<ActionResult<List<OrderResponse>>> GetActiveTakeAway([FromQuery] int? restaurantId)
    {
        var result = await _mediator.Send(new GetAllOrdersQuery(new OrderListFilter(
            TableType: Domain.Enums.RestaurantTableType.TakeAway,
            RestaurantId: restaurantId,
            ExcludeFinished: true)));
        return Ok(result);
    }

    // "OK" on the order screen: confirming an order and sending it to the kitchen needs no special permission.
    [HttpPost("{id:int}/submit")]
    public async Task<ActionResult<OrderResponse>> Submit(int id)
    {
        var result = await _mediator.Send(new SubmitOrderCommand(id));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersUpdate)]
    [HttpPost("{id:int}/start")]
    public async Task<ActionResult<OrderResponse>> Start(int id)
    {
        var result = await _mediator.Send(new StartOrderCommand(id));
        return Ok(result);
    }

    /// <summary>Sends a sale to the fiscal register again after it did not get through.</summary>
    [Authorize(Policy = AppPermissions.OrdersPay)]
    [HttpPost("{id:int}/fiscal-retry")]
    public async Task<ActionResult<Application.Orders.Dtos.Response.OrderFiscalResponse>> RetryFiscal(int id) =>
        Ok(await _mediator.Send(new Application.Orders.Commands.RetryFiscal.RetryOrderFiscalCommand(id)));

    [Authorize(Policy = AppPermissions.PosDeleteOrder)]
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<OrderResponse>> Cancel(int id, [FromQuery] string? reason, [FromQuery] string? note)
    {
        var result = await _mediator.Send(new CancelOrderCommand(id, reason, note));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersServe)]
    [HttpPut("{id}/serve")]
    public async Task<ActionResult<Application.Common.Responce.BaseResponse>> Serve(int id)
    {
        var result = await _mediator.Send(new ServeOrderCommand(id));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersPay)]
    [HttpPut("{id:int}/pay")]
    public async Task<ActionResult<OrderResponse>> Pay(int id, [FromBody] PayOrderRequest request)
    {
        var result = await _mediator.Send(new PayOrderCommand(id, request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("{id:int}/receipt")]
    public async Task<ActionResult<OrderReceiptResponse>> GetReceipt(
        int id, [FromQuery] int? paymentId = null, [FromQuery] bool? fiscal = null)
    {
        var result = await _mediator.Send(new GetOrderReceiptQuery(id, paymentId, fiscal));
        return Ok(result);
    }

    /// <summary>Part payments of the order and how much of each line they cover.</summary>
    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("{id:int}/payments")]
    public async Task<ActionResult<OrderPaymentsResponse>> GetPayments(int id)
    {
        var result = await _mediator.Send(new GetOrderPaymentsQuery(id));
        return Ok(result);
    }

    /// <summary>"Hesab": one guest pays for the chosen items; the order closes with the last share.</summary>
    [Authorize(Policy = AppPermissions.OrdersPay)]
    [HttpPost("{id:int}/pay-part")]
    public async Task<ActionResult<PartPaymentResponse>> PayPart(int id, [FromBody] PayOrderPartRequest request)
    {
        var result = await _mediator.Send(new PayOrderPartCommand(id, request));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.DiscountApply)]
    [HttpPost("{id:int}/apply-discount")]
    public async Task<ActionResult<OrderResponse>> ApplyDiscount(int id, [FromQuery] string? code, [FromQuery] int? discountId)
    {
        var result = await _mediator.Send(new ApplyDiscountToOrderCommand { OrderId = id, Code = code, DiscountId = discountId });
        return Ok(result);
    }

    /// <summary>"Servis haqqı qeyd etmək": the table's service charge, in manat (0 clears it) or as a percentage of the bill.</summary>
    [Authorize(Policy = AppPermissions.PosTableServiceCharge)]
    [HttpPut("{id:int}/service-charge")]
    public async Task<ActionResult<decimal>> SetServiceCharge(int id, [FromQuery] decimal amount, [FromQuery] decimal? percent = null)
    {
        var result = await _mediator.Send(new SetOrderServiceChargeCommand(id, amount, percent));
        return Ok(result);
    }

    /// <summary>"₼" / "%" buttons: a hand-typed discount instead of a code. Returns the discount in manat.</summary>
    [Authorize(Policy = AppPermissions.DiscountApply)]
    [HttpPost("{id:int}/manual-discount")]
    public async Task<ActionResult<decimal>> SetManualDiscount(
        int id, [FromQuery] DiscountType type, [FromQuery] decimal value)
    {
        var result = await _mediator.Send(new SetManualDiscountCommand(id, type, value));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.DiscountApply)]
    [HttpPost("{id:int}/remove-discount")]
    public async Task<ActionResult<OrderResponse>> RemoveDiscount(int id)
    {
        var result = await _mediator.Send(new RemoveDiscountFromOrderCommand { OrderId = id });
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.PosMoveTable)]
    [HttpPut("{id:int}/move-table")]
    public async Task<ActionResult<OrderResponse>> MoveTable(int id, [FromQuery] int newTableId)
    {
        var result = await _mediator.Send(new MoveOrderTableCommand(id, newTableId));
        return Ok(result);
    }

    // Pos.ChangeWaiter alone decides who may reassign the waiter — no supervisor code.
    [Authorize(Policy = AppPermissions.PosChangeWaiter)]
    [HttpPut("{id:int}/reassign-waiter")]
    public async Task<ActionResult<OrderResponse>> ReassignWaiter(int id, [FromBody] ReassignWaiterRequest request)
    {
        var result = await _mediator.Send(new ReassignOrderWaiterCommand(id, request.NewEmployeeId));
        return Ok(result);
    }

    [Authorize(Policy = AppPermissions.OrdersView)]
    [HttpGet("summary")]
    public async Task<ActionResult<OrderCards>> Summary([FromQuery] int? restaurantId, CancellationToken ct)
        => Ok(await _mediator.Send(new GetOrderCardsQuery(restaurantId), ct));
}