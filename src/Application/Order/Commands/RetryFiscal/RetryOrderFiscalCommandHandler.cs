using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Dtos.Response;
using MediatR;

namespace Application.Orders.Commands.RetryFiscal;

public class RetryOrderFiscalCommandHandler : IRequestHandler<RetryOrderFiscalCommand, OrderFiscalResponse>
{
    private readonly IOrderRepository _orders;
    private readonly IRestaurantFiscalService _fiscal;
    private readonly ICurrentUserService _currentUserService;

    public RetryOrderFiscalCommandHandler(
        IOrderRepository orders, IRestaurantFiscalService fiscal, ICurrentUserService currentUserService)
    {
        _orders = orders;
        _fiscal = fiscal;
        _currentUserService = currentUserService;
    }

    public async Task<OrderFiscalResponse> Handle(RetryOrderFiscalCommand request, CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdWithLinesAsync(request.OrderId, cancellationToken);
        if (order is null || !_currentUserService.CanAccessCompany(order.CompanyId))
            throw new NotFoundException("Sifariş tapılmadı.");

        var result = await _fiscal.RegisterOrderAsync(order.Id, cancellationToken, retry: true)
            ?? throw new BadRequestException("Bu sifarişdə vergi kassasına yenidən göndəriləcək ödəniş yoxdur.");

        return new OrderFiscalResponse
        {
            Status = (int)result.Status,
            ReceiptNo = result.ReceiptNo,
            Error = result.Error
        };
    }
}
