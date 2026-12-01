using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Sales;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Fiscal.Commands.RetryStoreFiscal;

public class RetryStoreFiscalCommandHandler : IRequestHandler<RetryStoreFiscalCommand, StoreSaleResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreFiscalService _fiscal;
    private readonly StoreSaleProcessor _processor;

    public RetryStoreFiscalCommandHandler(IStoreRepository repository, ICurrentUserService currentUser, StoreFiscalService fiscal, StoreSaleProcessor processor)
    {
        _repository = repository;
        _currentUser = currentUser;
        _fiscal = fiscal;
        _processor = processor;
    }

    public async Task<StoreSaleResponse> Handle(RetryStoreFiscalCommand command, CancellationToken ct)
    {
        var sale = await _repository.GetSaleAsync(command.SaleId, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Satış tapılmadı.");
        if (sale.Status != StoreSaleStatus.Completed)
            throw new BadRequestException("Yalnız tamamlanmış satış fiskal cihaza göndərilir.");
        if (sale.FiscalStatus == StoreFiscalStatus.Confirmed)
            throw new BadRequestException("Satış artıq fiskal təsdiq alıb.");

        await _fiscal.RegisterAsync(sale, force: true, ct);
        return await _processor.MapAsync(sale, ct);
    }
}
