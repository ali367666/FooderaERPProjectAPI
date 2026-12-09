using Application.Orders.Dtos.Response;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Services;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.ChangeReceiptPayment;

public class ChangeReceiptPaymentCommandHandler : IRequestHandler<ChangeReceiptPaymentCommand, ReceiptEditResponse>
{
    private readonly IOrderRepository _orders;
    private readonly IOrderPaymentRepository _payments;
    private readonly ICounterpartyRepository _counterparties;
    private readonly ICurrentUserService _user;
    private readonly IAuditLogService _audit;

    public ChangeReceiptPaymentCommandHandler(
        IOrderRepository orders, IOrderPaymentRepository payments,
        ICounterpartyRepository counterparties, ICurrentUserService user, IAuditLogService audit)
    {
        _orders = orders;
        _payments = payments;
        _counterparties = counterparties;
        _user = user;
        _audit = audit;
    }

    public async Task<ReceiptEditResponse> Handle(ChangeReceiptPaymentCommand command, CancellationToken ct)
    {
        var dto = command.Request;
        var order = await ReceiptEditGuards.LoadEditableAsync(_orders, _user, command.OrderId, dto.Reason, ct);

        if (!Enum.TryParse<PaymentMethod>(dto.Method, true, out var method) || method is not (PaymentMethod.Cash or PaymentMethod.Card))
            throw new BadRequestException("Ödəniş üsulu nağd və ya kart olmalıdır.");

        var payments = await _payments.GetByOrderIdAsync(order.Id, ct);
        Domain.Entities.OrderPayment? target = null;
        if (payments.Count > 0)
        {
            target = dto.PaymentId is { } pid ? payments.FirstOrDefault(p => p.Id == pid) : (payments.Count == 1 ? payments[0] : null);
            if (target is null)
                throw new BadRequestException(payments.Count > 1 ? "Qəbzdə bir neçə ödəniş var, hansını dəyişəcəyinizi seçin." : "Ödəniş tapılmadı.");
            if (target.Method == PaymentMethod.Credit)
                throw new BadRequestException("Borca yazılmış ödəniş dəyişdirilə bilməz.");
        }
        else if (order.PaymentMethod == PaymentMethod.Credit)
        {
            throw new BadRequestException("Borca yazılmış qəbz dəyişdirilə bilməz.");
        }

        var bank = method == PaymentMethod.Card
            ? await PaymentBankResolver.RequireAsync(_counterparties, order.CompanyId, dto.BankId, ct)
            : null;

        var oldMethod = target?.Method ?? order.PaymentMethod;
        var oldBank = target?.BankCounterpartyId ?? order.BankCounterpartyId;
        ReceiptEditor.ApplyPaymentMethod(order, payments, target, method, bank);

        _orders.Update(order);
        await _orders.SaveChangesAsync(ct);

        await _audit.LogAsync(new AuditLogEntry
        {
            EntityName = "Order",
            EntityId = order.Id.ToString(),
            ActionType = "ReceiptPaymentChanged",
            OldValues = JsonSerializer.Serialize(new { Method = oldMethod?.ToString(), BankId = oldBank }),
            NewValues = JsonSerializer.Serialize(new { Method = method.ToString(), BankId = bank?.Id, PaymentId = target?.Id }),
            Message = $"Qəbz {order.ReceiptNumber}: ödəniş üsulu {AzerbaijaniNames.Value(oldMethod)} → {AzerbaijaniNames.Value(method)}. Səbəb: {dto.Reason.Trim()}",
            UserId = _user.UserId,
            CompanyId = order.CompanyId,
        }, ct);

        return ReceiptEditGuards.Map(order);
    }
}
