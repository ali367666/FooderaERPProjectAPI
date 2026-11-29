using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Customers.Commands.AdjustStoreBonus;

public class AdjustStoreBonusCommandHandler : StoreCustomersHandlerBase, IRequestHandler<AdjustStoreBonusCommand, StoreCustomerResponse>
{
    public AdjustStoreBonusCommandHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
    }

    public async Task<StoreCustomerResponse> Handle(AdjustStoreBonusCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        var amount = R2(dto.Amount);
        if (amount == 0)
            throw new BadRequestException("Düzəliş məbləği 0 ola bilməz.");
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BadRequestException("Düzəlişin səbəbi yazılmalıdır.");

        var customer = await _customers.GetCustomerAsync(dto.CustomerId, companyId, ct) ?? throw new BadRequestException("Müştəri tapılmadı.");
        var balance = await _customers.GetBonusBalanceAsync(companyId, customer.Id, ct);
        if (balance + amount < 0)
            throw new BadRequestException($"Bonus balansı ({balance:0.00}) mənfi ola bilməz.");

        await _customers.AddBonusEntryAsync(new StoreBonusEntry
        {
            CompanyId = companyId,
            StoreCustomerId = customer.Id,
            Type = StoreBonusEntryType.Adjustment,
            Amount = amount,
            Note = dto.Reason.Trim(),
            CreatedByUserId = _currentUser.UserId,
        }, ct);
        await _customers.SaveChangesAsync(ct);
        return await MapOneAsync(customer, ct);
    }
}
