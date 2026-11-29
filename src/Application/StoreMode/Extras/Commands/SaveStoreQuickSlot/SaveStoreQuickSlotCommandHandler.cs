using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Extras.Commands.SaveStoreQuickSlot;

public class SaveStoreQuickSlotCommandHandler : StoreExtrasHandlerBase, IRequestHandler<SaveStoreQuickSlotCommand, List<StoreQuickSlotResponse>>
{
    public SaveStoreQuickSlotCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<List<StoreQuickSlotResponse>> Handle(SaveStoreQuickSlotCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;
        var slotCount = await SlotCountAsync(companyId, ct);
        if (dto.SlotNumber < 1 || dto.SlotNumber > slotCount)
            throw new BadRequestException($"Düymə nömrəsi 1 ilə {slotCount} arasında olmalıdır.");

        _ = await _repository.GetRegisterAsync(command.RegisterId, companyId, ct)
            ?? throw new NotFoundException("Kassa tapılmadı.");

        if (dto.ProductId is { } productId
            && (await _repository.GetProductAsync(productId, companyId, ct)) is null)
            throw new BadRequestException("Məhsul tapılmadı.");

        // The buttons are shared by every till of the company: they are kept under the company's first till.
        var ownerId = await OwnerRegisterIdAsync(companyId, ct);
        var slots = await _repository.GetQuickSlotsAsync(ownerId, ct);
        var slot = slots.FirstOrDefault(s => s.SlotNumber == dto.SlotNumber);

        if (dto.ProductId is null)
        {
            if (slot is not null)
                _repository.RemoveQuickSlot(slot);
        }
        else
        {
            if (slot is null)
            {
                slot = new StoreQuickSlot
                {
                    CompanyId = companyId,
                    StoreCashRegisterId = ownerId,
                    SlotNumber = dto.SlotNumber,
                    CreatedByUserId = _currentUser.UserId,
                };
                await _repository.AddQuickSlotAsync(slot, ct);
            }

            slot.StoreProductId = dto.ProductId;
            slot.Label = string.IsNullOrWhiteSpace(dto.Label) ? null : dto.Label.Trim();
            slot.Color = string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim();
        }

        await _repository.SaveChangesAsync(ct);
        return await LoadSlotsAsync(command.RegisterId, ct);
    }
}
