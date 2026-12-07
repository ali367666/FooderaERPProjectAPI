using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Extras;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreExtrasHandlerBase
{
    protected readonly IStoreRepository _repository;
    protected readonly ICurrentUserService _currentUser;
    protected readonly Application.StoreMode.Pricing.StorePricingService _pricing;

    protected StoreExtrasHandlerBase(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Pricing.StorePricingService pricing)
    {
        _repository = repository;
        _currentUser = currentUser;
        _pricing = pricing;
    }

    /// <summary>One shared set of quick buttons for the whole company; how many is a company setting.</summary>
    protected async Task<int> SlotCountAsync(int companyId, CancellationToken ct)
        => (await _repository.GetOrCreateSettingsAsync(companyId, ct)).QuickSlotCount;

    protected async Task<int> OwnerRegisterIdAsync(int companyId, CancellationToken ct)
        => (await _repository.GetRegistersAsync(companyId, null, ct)).OrderBy(r => r.Id).Select(r => (int?)r.Id).FirstOrDefault()
           ?? throw new NotFoundException("Əvvəlcə kassa yaradın.");

    protected async Task<List<StoreQuickSlotResponse>> LoadSlotsAsync(int registerId, CancellationToken ct)
    {
        var register = await _repository.GetRegisterAsync(registerId, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Kassa tapılmadı.");

        var saved = (await _repository.GetQuickSlotsAsync(await OwnerRegisterIdAsync(_currentUser.CompanyId, ct), ct)).ToDictionary(s => s.SlotNumber);
        var branchPrices = await _pricing.BranchPricesAsync(register.RestaurantId, saved.Values.Select(s => s.StoreProductId).OfType<int>().ToList(), ct);
        var count = await SlotCountAsync(_currentUser.CompanyId, ct);
        return Enumerable.Range(1, count).Select(n =>
        {
            saved.TryGetValue(n, out var s);
            return new StoreQuickSlotResponse
            {
                SlotNumber = n,
                ProductId = s?.StoreProductId,
                ProductName = s?.StoreProduct?.Name,
                SalePrice = s?.StoreProduct is { } sp
                    ? Application.StoreMode.Pricing.StorePricingService.Effective(sp.SalePrice, sp.CampaignPrice, sp.CampaignFromUtc, sp.CampaignToUtc, branchPrices.TryGetValue(sp.Id, out var bp) && bp > 0 ? bp : null, DateTime.UtcNow)
                    : null,
                Unit = s?.StoreProduct?.Unit,
                Label = s?.Label,
                Color = s?.Color,
            };
        }).ToList();
    }

    private static HeldCart ReadCart(string json) =>
        json.TrimStart().StartsWith('[')
            ? new HeldCart { Lines = JsonSerializer.Deserialize<List<HeldCartLine>>(json) ?? new() }
            : JsonSerializer.Deserialize<HeldCart>(json) ?? new();

    protected static StoreHeldSaleResponse MapHeld(StoreHeldSale h, IReadOnlyDictionary<int, string> names)
    {
        var cart = ReadCart(h.CartJson);
        return new()
        {
            Id = h.Id,
            Title = h.Title,
            CreatedAtUtc = h.CreatedAtUtc,
            ItemCount = h.ItemCount,
            Total = h.Total,
            CashierUserId = h.CashierUserId,
            CashierName = names.TryGetValue(h.CashierUserId, out var n) ? n : null,
            Lines = cart.Lines,
            GeneralDiscount = cart.GeneralDiscount,
            GeneralDiscountIsPercent = cart.GeneralDiscountIsPercent,
        };
    }

    protected static StoreSerialUnitResponse MapSerial(StoreSerialUnit u, bool withHistory) => new()
    {
        Id = u.Id,
        SerialNumber = u.SerialNumber,
        ProductId = u.StoreProductId,
        ProductName = u.StoreProduct?.Name ?? string.Empty,
        WarehouseId = u.WarehouseId,
        WarehouseName = u.Warehouse?.Name,
        Status = u.Status,
        SoldAtUtc = u.SoldAtUtc,
        History = withHistory
            ? u.Events.OrderBy(e => e.CreatedAtUtc).ThenBy(e => e.Id).Select(e => new StoreSerialEventResponse
            {
                Type = e.Type,
                CreatedAtUtc = e.CreatedAtUtc,
                DocumentType = e.DocumentType,
                DocumentNo = e.DocumentNo,
                Note = e.Note,
            }).ToList()
            : new(),
    };
}
