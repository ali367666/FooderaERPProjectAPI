using Application.Orders.Dtos.Response;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Services;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.EditReceiptLine;

public class EditReceiptLineCommandHandler : IRequestHandler<EditReceiptLineCommand, ReceiptEditResponse>
{
    private readonly IOrderRepository _orders;
    private readonly IOrderPaymentRepository _payments;
    private readonly IRecipeStockDeductionService _stock;
    private readonly ICurrentUserService _user;
    private readonly IAuditLogService _audit;

    public EditReceiptLineCommandHandler(
        IOrderRepository orders, IOrderPaymentRepository payments,
        IRecipeStockDeductionService stock, ICurrentUserService user, IAuditLogService audit)
    {
        _orders = orders;
        _payments = payments;
        _stock = stock;
        _user = user;
        _audit = audit;
    }

    public async Task<ReceiptEditResponse> Handle(EditReceiptLineCommand command, CancellationToken ct)
    {
        var dto = command.Request;
        var order = await ReceiptEditGuards.LoadEditableAsync(_orders, _user, command.OrderId, dto.Reason, ct);

        if (order.IsFiscal)
            throw new BadRequestException("Fiskal çekin məhsulları dəyişdirilə bilməz.");
        if (dto.Quantity < 0)
            throw new BadRequestException("Say mənfi ola bilməz.");

        var line = order.Lines.DistinctBy(l => l.Id).FirstOrDefault(l => l.Id == command.LineId && l.Status != OrderLineStatus.Cancelled)
            ?? throw new NotFoundException("Qəbzdə belə məhsul yoxdur.");
        if (line.ParentLineId is not null || line.MenuItem.IsSet)
            throw new BadRequestException("Set və onun tərkibi dəyişdirilə bilməz.");
        if (line.MenuItem.IsTimeBased)
            throw new BadRequestException("Vaxtla hesablanan məhsulun sayı dəyişdirilə bilməz.");
        if (dto.Quantity == line.Quantity)
            throw new BadRequestException("Say dəyişməyib.");
        if (dto.Quantity == 0 && order.Lines.DistinctBy(l => l.Id).Count(l => l.Status != OrderLineStatus.Cancelled && l.ParentLineId == null) <= 1)
            throw new BadRequestException("Qəbzdə ən azı bir məhsul qalmalıdır.");

        var payments = await _payments.GetByOrderIdAsync(order.Id, ct);
        if (payments.Count > 1)
            throw new BadRequestException("Bir neçə ödənişlə bağlanmış qəbzin məhsulları dəyişdirilə bilməz.");
        if (payments.Any(p => p.Method == PaymentMethod.Credit) || order.PaymentMethod == PaymentMethod.Credit)
            throw new BadRequestException("Borca yazılmış qəbzin məhsulları dəyişdirilə bilməz.");

        var oldQuantity = line.Quantity;
        var oldTotal = order.TotalAmount;

        // The stock follows the new quantity: what was taken off for the old quantity is given back and the new quantity is taken.
        var wasDeducted = line.IsStockDeducted;
        if (wasDeducted)
            await _stock.RestoreForOrderLineAsync(line, ct);
        ReceiptEditor.ApplyLineQuantity(order, line, dto.Quantity, payments);
        if (wasDeducted && dto.Quantity > 0)
            await _stock.DeductForOrderLineAsync(line, ct);

        _orders.Update(order);
        await _orders.SaveChangesAsync(ct);

        await _audit.LogAsync(new AuditLogEntry
        {
            EntityName = "Order",
            EntityId = order.Id.ToString(),
            ActionType = "ReceiptItemsChanged",
            OldValues = JsonSerializer.Serialize(new { LineId = line.Id, Quantity = oldQuantity, Total = oldTotal }),
            NewValues = JsonSerializer.Serialize(new { LineId = line.Id, Quantity = dto.Quantity, Total = order.TotalAmount }),
            Message = $"Qəbz {order.ReceiptNumber}: {line.MenuItem.Name} {oldQuantity} → {dto.Quantity}, cəmi {oldTotal:0.00} → {order.TotalAmount:0.00}. Səbəb: {dto.Reason.Trim()}",
            UserId = _user.UserId,
            CompanyId = order.CompanyId,
        }, ct);

        return ReceiptEditGuards.Map(order);
    }
}
