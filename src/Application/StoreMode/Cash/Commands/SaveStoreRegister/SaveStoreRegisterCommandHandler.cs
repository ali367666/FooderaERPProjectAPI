using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Cash.Commands.SaveStoreRegister;

public class SaveStoreRegisterCommandHandler : StoreCashHandlerBase, IRequestHandler<SaveStoreRegisterCommand, StoreCashRegisterResponse>
{
    public SaveStoreRegisterCommandHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser)
        : base(repository, customers, currentUser)
    {
    }

    public async Task<StoreCashRegisterResponse> Handle(SaveStoreRegisterCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Kassanın adı boş ola bilməz.");
        if (!await _repository.BranchExistsAsync(companyId, dto.RestaurantId, ct))
            throw new BadRequestException("Filial tapılmadı.");
        if (!await _repository.WarehouseInBranchAsync(companyId, dto.WarehouseId, dto.RestaurantId, ct))
            throw new BadRequestException("Seçilmiş anbar bu filiala aid deyil.");

        StoreCashRegister register;
        if (command.Id is { } id)
        {
            register = await _repository.GetRegisterAsync(id, companyId, ct)
                ?? throw new NotFoundException("Kassa tapılmadı.");
            if (register.WarehouseId != dto.WarehouseId
                && await _repository.GetOpenShiftForRegisterAsync(register.Id, ct) is not null)
                throw new BadRequestException("Növbə açıq olan kassanın anbarını dəyişmək olmaz.");
        }
        else
        {
            register = new StoreCashRegister { CompanyId = companyId, CreatedByUserId = _currentUser.UserId };
            await _repository.AddRegisterAsync(register, ct);
        }

        register.RestaurantId = dto.RestaurantId;
        register.WarehouseId = dto.WarehouseId;
        register.Name = dto.Name.Trim();
        register.IsActive = dto.IsActive;
        await _repository.SaveChangesAsync(ct);

        var all = await _repository.GetRegistersAsync(companyId, dto.RestaurantId, ct);
        var saved = all.First(r => r.Id == register.Id);
        var fiscalBranches = await _repository.GetFiscalBranchIdsAsync(companyId, ct);
        return new StoreCashRegisterResponse
        {
            Id = saved.Id,
            RestaurantId = saved.RestaurantId,
            RestaurantName = saved.Restaurant?.Name ?? string.Empty,
            WarehouseId = saved.WarehouseId,
            WarehouseName = saved.Warehouse?.Name ?? string.Empty,
            Name = saved.Name,
            IsActive = saved.IsActive,
            HasFiscalDevice = fiscalBranches.Contains(saved.RestaurantId),
        };
    }
}
