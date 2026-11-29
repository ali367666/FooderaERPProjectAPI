using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Sales;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Returns.Commands.CreateStoreExchange;

public class CreateStoreExchangeCommandHandler : IRequestHandler<CreateStoreExchangeCommand, StoreExchangeResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreReturnProcessor _returns;
    private readonly StoreSaleProcessor _sales;

    public CreateStoreExchangeCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreReturnProcessor returns, StoreSaleProcessor sales)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _returns = returns;
        _sales = sales;
    }

    public async Task<StoreExchangeResponse> Handle(CreateStoreExchangeCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        if (dto.Return is null || dto.NewSale is null)
            throw new BadRequestException("Dəyişdirmədə həm qaytarılan, həm yeni məhsullar olmalıdır.");

        if (dto.Return.OperationId != Guid.Empty
            && await _repository.GetReturnByOperationAsync(companyId, dto.Return.OperationId, ct) is { } existing
            && existing.ExchangeSaleId is { } existingSaleId
            && await _repository.GetSaleAsync(existingSaleId, companyId, ct) is { } existingSale)
            return new StoreExchangeResponse
            {
                Return = await _returns.MapAsync(existing, ct),
                Sale = await _sales.MapAsync(existingSale, ct),
            };

        var preparedReturn = await _returns.PrepareAsync(dto.Return, ct);
        if (dto.NewSale.StoreCashRegisterId != preparedReturn.Return.StoreCashRegisterId)
            throw new BadRequestException("Dəyişdirmə növbəsi açıq olan kassada aparılmalıdır.");

        // The returned value pays for the new goods first; what is left over goes back as a refund.
        var refundable = preparedReturn.Return.RefundAmount;
        var preparedSale = await _sales.PrepareAsync(dto.NewSale, refundable, preparedReturn.IncomingStock, ct);
        var creditUsed = preparedSale.Sale.Payments
            .Where(p => p.Method == StorePaymentMethod.ReturnCredit).Sum(p => p.Amount);
        preparedReturn.Return.RefundAmount = refundable - creditUsed;

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _returns.PersistAsync(preparedReturn, ct);
            await _sales.PersistAsync(preparedSale, ct);
            preparedReturn.Return.ExchangeSaleId = preparedSale.Sale.Id;
            await _repository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new BadRequestException("Stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
        }

        return new StoreExchangeResponse
        {
            Return = await _returns.MapAsync(preparedReturn.Return, ct),
            Sale = await _sales.MapAsync(preparedSale.Sale, ct),
        };
    }
}
