using Application.Orders.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;

namespace Application.Orders;

internal static class ReceiptEditGuards
{
    public static async Task<Domain.Entities.Order> LoadEditableAsync(
        IOrderRepository orders, ICurrentUserService user, int orderId, string reason, CancellationToken ct)
    {
        var order = await orders.GetByIdWithLinesAsync(orderId, ct);
        if (order is null || !user.CanAccessCompany(order.CompanyId))
            throw new NotFoundException("Qəbz tapılmadı.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("Düzəlişin səbəbini yazın.");
        if (!order.IsPaid || order.Status != OrderStatus.Paid)
            throw new BadRequestException("Yalnız ödənilmiş qəbz düzəldilə bilər.");
        return order;
    }

    public static ReceiptEditResponse Map(Domain.Entities.Order o) => new()
    {
        OrderId = o.Id,
        ReceiptNumber = o.ReceiptNumber,
        TotalAmount = o.TotalAmount,
        PaymentMethod = o.PaymentMethod?.ToString(),
        PaidAmount = o.PaidAmount,
        ChangeAmount = o.ChangeAmount,
    };
}
