using Application.StoreMode.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Trade;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreSuppliersHandlerBase
{
    protected static StoreSupplierResponse Map(StoreSupplier s, decimal balance) => new()
    {
        Id = s.Id,
        Name = s.Name,
        LegalName = s.LegalName,
        Phone = s.Phone,
        Email = s.Email,
        Address = s.Address,
        TaxNumber = s.TaxNumber,
        Note = s.Note,
        PaymentTermDays = s.PaymentTermDays,
        IsActive = s.IsActive,
        Balance = balance,
    };
}
