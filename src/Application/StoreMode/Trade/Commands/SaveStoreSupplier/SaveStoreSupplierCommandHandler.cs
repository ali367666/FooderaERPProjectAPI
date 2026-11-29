using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Commands.SaveStoreSupplier;

public class SaveStoreSupplierCommandHandler : StoreSuppliersHandlerBase, IRequestHandler<SaveStoreSupplierCommand, StoreSupplierResponse>
{
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreSupplierCommandHandler(IStoreTradeRepository trade, ICurrentUserService currentUser)
    {
        _trade = trade;
        _currentUser = currentUser;
    }

    public async Task<StoreSupplierResponse> Handle(SaveStoreSupplierCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Təchizatçının adı boş ola bilməz.");
        if (dto.PaymentTermDays < 0)
            throw new BadRequestException("Ödəniş müddəti mənfi ola bilməz.");

        StoreSupplier supplier;
        var isNew = command.Id is null;
        if (command.Id is { } id)
        {
            supplier = await _trade.GetSupplierAsync(id, companyId, ct) ?? throw new NotFoundException("Təchizatçı tapılmadı.");
        }
        else
        {
            supplier = new StoreSupplier { CompanyId = companyId, CreatedByUserId = _currentUser.UserId };
            await _trade.AddSupplierAsync(supplier, ct);
        }

        string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        supplier.Name = dto.Name.Trim();
        supplier.LegalName = Clean(dto.LegalName);
        supplier.Phone = Clean(dto.Phone);
        supplier.Email = Clean(dto.Email);
        supplier.Address = Clean(dto.Address);
        supplier.TaxNumber = Clean(dto.TaxNumber);
        supplier.Note = Clean(dto.Note);
        supplier.PaymentTermDays = dto.PaymentTermDays;
        supplier.IsActive = dto.IsActive;
        await _trade.SaveChangesAsync(ct);

        // What the store already owed before the system: the first ledger entry of the account.
        if (isNew && dto.OpeningBalance is { } opening && opening != 0)
        {
            await _trade.AddLedgerEntryAsync(new StoreLedgerEntry
            {
                CompanyId = companyId,
                PartyType = StoreLedgerPartyType.Supplier,
                PartyId = supplier.Id,
                Type = StoreLedgerEntryType.OpeningBalance,
                Amount = StorePaymentService.R2(opening),
                Note = "Başlanğıc qalıq",
                CreatedByUserId = _currentUser.UserId,
            }, ct);
            await _trade.SaveChangesAsync(ct);
        }

        return Map(supplier, await _trade.GetLedgerBalanceAsync(companyId, StoreLedgerPartyType.Supplier, supplier.Id, ct));
    }
}
