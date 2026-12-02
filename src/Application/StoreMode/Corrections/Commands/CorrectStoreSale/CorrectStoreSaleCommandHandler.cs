using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Sales;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Corrections.Commands.CorrectStoreSale;

/// <summary>
/// Corrects a posted sale in place: quantities and prices of its lines, and how it was paid. The stock follows the quantities, the
/// shift's cash follows the payments. Only simple sales qualify (no customer, no serial goods, no fiscal receipt, open shift, no returns).
/// </summary>
public class CorrectStoreSaleCommandHandler : IRequestHandler<CorrectStoreSaleCommand, StoreSaleResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly StoreSaleProcessor _processor;
    private readonly ICompanySettingsRepository _companySettings;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public CorrectStoreSaleCommandHandler(
        IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreSaleProcessor processor,
        ICompanySettingsRepository companySettings, Application.StoreMode.Access.StoreAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _processor = processor;
        _companySettings = companySettings;
        _access = access;
    }

    public async Task<StoreSaleResponse> Handle(CorrectStoreSaleCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;
        var reason = await StoreCorrectionGuard.EnsureAsync(_companySettings, companyId, dto.Reason, ct);

        var sale = await _repository.GetSaleAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Satış tapılmadı.");
        await _access.EnsureWarehouseAsync(sale.WarehouseId, ct);
        if (sale.Status != StoreSaleStatus.Completed)
            throw new BadRequestException("Ləğv edilmiş satış düzəldilmir.");
        if (sale.StoreCustomerId is not null || sale.DebtAmount > 0 || sale.BonusSpent > 0 || sale.BonusEarned > 0)
            throw new BadRequestException("Müştəri kartı, bonus və ya borcu olan satış düzəldilmir; ləğv edib yenidən yazın.");
        if (sale.FiscalStatus is StoreFiscalStatus.Confirmed or StoreFiscalStatus.Pending)
            throw new BadRequestException("Fiskal çeki göndərilmiş satış düzəldilmir.");
        if (sale.Payments.Any(p => p.Method is not (StorePaymentMethod.Cash or StorePaymentMethod.Card)))
            throw new BadRequestException("Nağd/kartdan başqa ödənişi olan satış düzəldilmir.");
        if ((await _repository.GetReturnsForSaleAsync(sale.Id, ct)).Count > 0)
            throw new BadRequestException("Bu satışdan geri qaytarma olub; düzəltmək olmaz.");
        var shift = await _repository.GetShiftAsync(sale.StoreCashShiftId, companyId, ct)
            ?? throw new NotFoundException("Satışın növbəsi tapılmadı.");
        if (shift.Status != StoreShiftStatus.Open)
            throw new BadRequestException("Növbə bağlanıb; satışı düzəltmək olmur, geri qaytarma ilə düzəldin.");
        if ((await _repository.GetSerialUnitsForSaleLinesAsync(sale.Lines.Select(l => l.Id).ToList(), ct)).Count > 0)
            throw new BadRequestException("IMEI/serial izlənən məhsullu satış düzəldilmir.");

        // What every existing line becomes; a line missing from the request is removed.
        var byLine = new Dictionary<int, (decimal Quantity, decimal Price)>();
        foreach (var l in dto.Lines ?? new())
        {
            if (sale.Lines.All(x => x.Id != l.LineId))
                throw new BadRequestException("Düzəlişdəki sətirlərdən biri bu satışa aid deyil.");
            if (byLine.ContainsKey(l.LineId))
                throw new BadRequestException("Eyni sətir iki dəfə göndərilib.");
            if (l.Quantity < 0 || l.UnitPrice < 0)
                throw new BadRequestException("Miqdar və qiymət mənfi ola bilməz.");
            byLine[l.LineId] = (l.Quantity, l.UnitPrice);
        }

        var kept = sale.Lines.Where(l => byLine.TryGetValue(l.Id, out var w) && w.Quantity > 0).ToList();
        if (kept.Count == 0)
            throw new BadRequestException("Bütün sətirləri silmək olmaz; satışı ləğv edin.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            // Stock follows the change in quantity, product by product.
            var delta = new Dictionary<int, decimal>();
            foreach (var line in sale.Lines)
            {
                var newQuantity = byLine.TryGetValue(line.Id, out var w) ? w.Quantity : 0m;
                delta[line.StoreProductId] = delta.GetValueOrDefault(line.StoreProductId) + (newQuantity - line.Quantity);
            }
            foreach (var (productId, change) in delta.Where(d => d.Value != 0))
            {
                var balance = await _repository.GetOrCreateBalanceAsync(companyId, sale.WarehouseId, productId, ct);
                if (change > 0 && balance.Quantity < change)
                    throw new BadRequestException(
                        $"\"{sale.Lines.First(l => l.StoreProductId == productId).ProductName}\" anbarda kifayət qədər yoxdur (lazımdır: {change}, var: {balance.Quantity}).");

                var before = balance.Quantity;
                balance.Quantity -= change;
                await _repository.AddMovementAsync(new StoreStockMovement
                {
                    CompanyId = companyId,
                    WarehouseId = sale.WarehouseId,
                    StoreProductId = productId,
                    Type = change < 0 ? StoreStockMovementType.SaleCancel : StoreStockMovementType.Sale,
                    Quantity = -change,
                    BalanceBefore = before,
                    BalanceAfter = balance.Quantity,
                    UnitCost = sale.Lines.First(l => l.StoreProductId == productId).UnitCost,
                    DocumentType = "Sale",
                    DocumentId = sale.Id,
                    DocumentNo = sale.DocumentNo,
                    Reason = $"Çek düzəlişi: {reason}",
                    CreatedByUserId = userId,
                }, ct);
            }

            foreach (var line in sale.Lines.Where(l => !kept.Contains(l)).ToList())
                sale.Lines.Remove(line);

            foreach (var line in kept)
            {
                var (quantity, price) = byLine[line.Id];
                var oldQuantity = line.Quantity;
                var discount = oldQuantity > 0 ? StoreSaleProcessor.R2(line.DiscountAmount * quantity / oldQuantity) : 0m;
                var gross = StoreSaleProcessor.R2(quantity * price);
                if (discount > gross)
                    discount = gross;

                if (price != line.UnitPrice)
                    line.PriceChangeReason = $"Düzəliş: {reason}";
                line.Quantity = quantity;
                line.UnitPrice = price;
                line.DiscountAmount = discount;
                line.LineTotal = gross - discount;
                line.VatAmount = line.VatPercent > 0
                    ? StoreSaleProcessor.R2(line.LineTotal * line.VatPercent / (100 + line.VatPercent))
                    : 0m;
            }

            sale.SubTotal = kept.Sum(l => StoreSaleProcessor.R2(l.Quantity * l.UnitPrice));
            sale.DiscountTotal = kept.Sum(l => l.DiscountAmount);
            sale.VatTotal = kept.Sum(l => l.VatAmount);
            sale.Total = kept.Sum(l => l.LineTotal);

            // Payments are replaced: the card takes what it takes, the cash covers the rest, the change goes back.
            var card = (dto.Payments ?? new()).Where(p => p.Method == StorePaymentMethod.Card).Sum(p => p.Amount);
            var cash = (dto.Payments ?? new()).Where(p => p.Method == StorePaymentMethod.Cash).Sum(p => p.Amount);
            if ((dto.Payments ?? new()).Any(p => p.Method is not (StorePaymentMethod.Cash or StorePaymentMethod.Card) || p.Amount < 0))
                throw new BadRequestException("Düzəlişdə yalnız nağd və kart ödənişi göstərilə bilər.");
            if (card > sale.Total)
                throw new BadRequestException("Kart məbləği satışın məbləğindən çox ola bilməz.");
            if (cash + card < sale.Total)
                throw new BadRequestException("Ödənişlər satışın məbləğini örtmür.");

            sale.Payments.Clear();
            foreach (var p in dto.Payments!.Where(p => p.Amount > 0))
                sale.Payments.Add(new StoreSalePayment { Method = p.Method, Amount = p.Amount, Reference = p.Reference });
            sale.PaidTotal = card + cash;
            sale.ChangeAmount = Math.Max(0m, card + cash - sale.Total);
            sale.Note = string.IsNullOrWhiteSpace(sale.Note) ? $"Düzəliş: {reason}" : $"{sale.Note} | Düzəliş: {reason}";

            await _repository.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            throw new BadRequestException("Satış və ya stok başqa əməliyyatla dəyişdi. Yenidən cəhd edin.");
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return await _processor.MapAsync(sale, ct);
    }
}
