using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Notifications;
using Domain.Constants;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Sales.Commands.CreateStoreSale;

public class CreateStoreSaleCommandHandler : IRequestHandler<CreateStoreSaleCommand, StoreSaleResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreSaleProcessor _processor;
    private readonly StoreNotifier _notifier;

    public CreateStoreSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreSaleProcessor processor, StoreNotifier notifier)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _processor = processor;
        _notifier = notifier;
    }

    public async Task<StoreSaleResponse> Handle(CreateStoreSaleCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        // A resent request returns the sale that was already made instead of making a second one.
        if (dto.OperationId != Guid.Empty
            && await _repository.GetSaleByOperationAsync(companyId, dto.OperationId, ct) is { } existing)
            return await _processor.MapAsync(existing, ct);

        if (dto.Payments is null || dto.Payments.Count == 0)
            throw new BadRequestException("Ödəniş daxil edilməyib.");

        var prepared = await _processor.PrepareAsync(dto, 0m, null, ct);

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _processor.PersistAsync(prepared, ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new BadRequestException("Stok başqa satışla dəyişdi. Yenidən cəhd edin.");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(ct);

            // Two identical requests at once: the second hits the unique operation id and gets the first sale.
            if (await _repository.GetSaleByOperationAsync(companyId, dto.OperationId, ct) is { } twin)
                return await _processor.MapAsync(twin, ct);
            throw;
        }

        // Products pushed to or below their minimum are announced to those who restock.
        foreach (var (name, quantity, minimum) in prepared.LowStock)
            await _notifier.NotifyHoldersAsync(
                AppPermissions.StoreStockView, "Minimum stok",
                $"\"{name}\" minimuma çatdı: qalıq {quantity:0.##}, minimum {minimum:0.##}.", "StoreLowStock", prepared.Sale.Id, "StoreSale", ct);

        return await _processor.MapAsync(prepared.Sale, ct);
    }
}
