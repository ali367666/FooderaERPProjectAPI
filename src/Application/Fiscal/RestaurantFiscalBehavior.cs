using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Commands.Pay;
using Application.Orders.Commands.PayPart;
using Application.QuickSales.Commands.Create;
using Application.QuickSales.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Fiscal;

/// <summary>After a restaurant payment is saved, sends it to the branch's fiscal register when its lamp was on.</summary>
public sealed class RestaurantFiscalBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IRestaurantFiscalService _fiscal;

    public RestaurantFiscalBehavior(IRestaurantFiscalService fiscal)
    {
        _fiscal = fiscal;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var response = await next();

        switch (request, (object?)response)
        {
            case (PayOrderCommand pay, _):
                await _fiscal.RegisterOrderAsync(pay.OrderId, ct);
                break;
            case (PayOrderPartCommand part, _):
                await _fiscal.RegisterOrderAsync(part.OrderId, ct);
                break;
            case (QuickSaleCommand, QuickSaleResponse sale):
                // The receipt in the answer was built before the register replied.
                if (await _fiscal.RegisterOrderAsync(sale.OrderId, ct) is { } result)
                {
                    sale.Receipt.FiscalStatus = (int)result.Status;
                    sale.Receipt.FiscalReceiptNo = result.ReceiptNo;
                }
                break;
        }

        return response;
    }
}
