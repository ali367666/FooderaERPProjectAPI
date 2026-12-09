using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Customers.Commands.SaveStoreCustomer;

public class SaveStoreCustomerCommandHandler : StoreCustomersHandlerBase, IRequestHandler<SaveStoreCustomerCommand, StoreCustomerResponse>
{
    public SaveStoreCustomerCommandHandler(
        IStoreCustomerRepository customers, IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, StoreBonusExpiryService bonusExpiry)
        : base(customers, trade, store, currentUser, bonusExpiry)
    {
    }

    public async Task<StoreCustomerResponse> Handle(SaveStoreCustomerCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Müştərinin adı boş ola bilməz.");
        if (dto.CreditLimit < 0)
            throw new BadRequestException("Kredit limiti mənfi ola bilməz.");

        StoreCustomer customer;
        if (command.Id is { } id)
        {
            customer = await _customers.GetCustomerAsync(id, companyId, ct) ?? throw new NotFoundException("Müştəri tapılmadı.");
        }
        else
        {
            customer = new StoreCustomer { CompanyId = companyId, Code = Guid.NewGuid().ToString("N")[..20], CreatedByUserId = _currentUser.UserId };
        }

        var code = string.IsNullOrWhiteSpace(dto.Code) ? null : dto.Code.Trim();
        if (code is not null && await _customers.CodeExistsAsync(companyId, code, command.Id, ct))
            throw new BadRequestException($"\"{code}\" kodu başqa müştərinin kartındadır.");

        string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        customer.Name = dto.Name.Trim();
        customer.Phone = Clean(dto.Phone);
        customer.Email = Clean(dto.Email);
        customer.Note = Clean(dto.Note);
        customer.CreditLimit = R2(dto.CreditLimit);

        // A higher (or lower) bonus percent for this customer is a bonus decision: it needs the bonus-adjust permission.
        var newPercent = dto.BonusPercentOverride is { } pct ? R2(pct) : (decimal?)null;
        if (newPercent is < 0 or > 100)
            throw new BadRequestException("Bonus faizi 0 ilə 100 arasında olmalıdır.");
        if (newPercent != customer.BonusPercentOverride)
        {
            if (!_currentUser.HasPermission(Domain.Constants.AppPermissions.StoreBonusAdjust))
                throw new BadRequestException("Müştərinin bonus faizini dəyişmək icazəniz yoxdur.");
            customer.BonusPercentOverride = newPercent;
        }
        customer.IsActive = dto.IsActive;
        if (code is not null)
            customer.Code = code;

        // Added only now that every check has passed, so a refused card is never left half-built in the context.
        if (command.Id is null)
            await _customers.AddCustomerAsync(customer, ct);

        await _customers.SaveChangesAsync(ct);
        if (command.Id is null && code is null)
        {
            customer.Code = $"C-{customer.Id:D6}";
            await _customers.SaveChangesAsync(ct);
        }

        return await MapOneAsync(customer, ct);
    }
}
