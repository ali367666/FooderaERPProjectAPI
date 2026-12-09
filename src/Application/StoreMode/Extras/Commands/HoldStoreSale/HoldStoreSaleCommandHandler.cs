using Application.StoreMode.Dtos.Response;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.Extras.Commands.HoldStoreSale;

public class HoldStoreSaleCommandHandler : StoreExtrasHandlerBase, IRequestHandler<HoldStoreSaleCommand, StoreHeldSaleResponse>
{
    public HoldStoreSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
        : base(repository, currentUser, pricing)
    {
    }

    public async Task<StoreHeldSaleResponse> Handle(HoldStoreSaleCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new BadRequestException("Səbət boşdur.");

        var register = await _repository.GetRegisterAsync(dto.StoreCashRegisterId, companyId, ct)
            ?? throw new BadRequestException("Kassa tapılmadı.");
        var shift = await _repository.GetOpenShiftForRegisterAsync(register.Id, ct)
            ?? throw new BadRequestException("Satışı saxlamaq üçün növbə açıq olmalıdır.");
        if (shift.CashierUserId != userId)
            throw new BadRequestException("Bu kassada başqa kassirin növbəsi açıqdır.");

        var products = (await _repository.GetProductsByIdsAsync(companyId, dto.Lines.Select(l => l.ProductId).Distinct().ToList(), ct))
            .ToDictionary(p => p.Id);
        decimal total = 0;
        foreach (var line in dto.Lines)
        {
            if (!products.TryGetValue(line.ProductId, out var p))
                throw new BadRequestException("Səbətdəki məhsullardan biri tapılmadı.");
            if (line.Quantity <= 0)
                throw new BadRequestException("Miqdar 0-dan böyük olmalıdır.");
            if (line.OverridePrice < 0)
                throw new BadRequestException("Qiymət mənfi ola bilməz.");
            var price = line.OverridePrice ?? p.EffectivePrice(DateTime.UtcNow);
            total += Math.Round(line.Quantity * price, 2, MidpointRounding.AwayFromZero) - line.DiscountAmount;
        }

        if (dto.GeneralDiscount < 0)
            throw new BadRequestException("Endirim mənfi ola bilməz.");
        total -= dto.GeneralDiscountIsPercent
            ? total * Math.Min(dto.GeneralDiscount, 100) / 100
            : Math.Min(dto.GeneralDiscount, total);

        var held = new StoreHeldSale
        {
            CompanyId = companyId,
            StoreCashRegisterId = register.Id,
            CashierUserId = userId,
            Title = string.IsNullOrWhiteSpace(dto.Title) ? null : dto.Title.Trim(),
            CartJson = JsonSerializer.Serialize(new HeldCart
            {
                Lines = dto.Lines,
                GeneralDiscount = dto.GeneralDiscount,
                GeneralDiscountIsPercent = dto.GeneralDiscountIsPercent,
            }),
            ItemCount = dto.Lines.Count,
            Total = Math.Round(total, 2, MidpointRounding.AwayFromZero),
            CreatedByUserId = userId,
        };
        await _repository.AddHeldSaleAsync(held, ct);
        await _repository.SaveChangesAsync(ct);

        var names = await _repository.GetUserNamesAsync(new[] { userId }, ct);
        return MapHeld(held, names);
    }
}
