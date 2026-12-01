using Application.Common.Interfaces.Abstracts.Services;
using Application.Fiscal.Models;
using Application.SaleReturn;
using Application.StoreMode.Returns.Commands.CreateStoreExchange;
using Application.StoreMode.Returns.Commands.CreateStoreReturn;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.Fiscal;

/// <summary>After a return is saved, gives it back on the fiscal register when the original sale was fiscal.</summary>
public sealed class ReturnFiscalBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IReturnFiscalService _fiscal;

    public ReturnFiscalBehavior(IReturnFiscalService fiscal)
    {
        _fiscal = fiscal;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var response = await next();

        switch (request, (object?)response)
        {
            case (CreateStoreReturnCommand, StoreReturnResponse back):
                Apply(back, await _fiscal.RegisterStoreReturnAsync(back.Id, ct));
                break;
            case (CreateStoreExchangeCommand, StoreExchangeResponse exchange):
                Apply(exchange.Return, await _fiscal.RegisterStoreReturnAsync(exchange.Return.Id, ct));
                break;
            case (CreateSaleReturnCommand, SaleReturnResponse back):
                if (await _fiscal.RegisterSaleReturnAsync(back.Id, ct) is { } result)
                {
                    back.FiscalStatus = (int)result.Status;
                    back.FiscalReceiptNo = result.ReceiptNo;
                    back.FiscalError = result.Error;
                }
                break;
        }

        return response;
    }

    private static void Apply(StoreReturnResponse response, FiscalResult? result)
    {
        if (result is null)
            return;

        response.FiscalStatus = (int)result.Status;
        response.FiscalReceiptNo = result.ReceiptNo;
        response.FiscalError = result.Error;
    }
}
