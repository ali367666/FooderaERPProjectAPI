using Application.StoreMode.Pricing.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Pricing.Commands.SaveStoreBranchPrices;

public class SaveStoreBranchPricesCommandHandler : IRequestHandler<SaveStoreBranchPricesCommand, List<StoreBranchPriceItem>>
{
    private readonly IStorePricingRepository _repository;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreBranchPricesCommandHandler(
        IStorePricingRepository repository, IStoreRepository store, ICurrentUserService currentUser)
    {
        _repository = repository;
        _store = store;
        _currentUser = currentUser;
    }

    public async Task<List<StoreBranchPriceItem>> Handle(SaveStoreBranchPricesCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        _ = await _store.GetProductAsync(command.ProductId, companyId, ct) ?? throw new NotFoundException("Məhsul tapılmadı.");

        var items = command.Request.Prices;
        if (items.Select(i => i.BranchId).Distinct().Count() != items.Count)
            throw new BadRequestException("Eyni filial iki dəfə yazılıb.");
        foreach (var i in items)
        {
            if (i.SalePrice <= 0)
                throw new BadRequestException("Filial qiyməti 0-dan böyük olmalıdır (qiymət boşdursa sətri silin).");
            if (!await _store.BranchExistsAsync(companyId, i.BranchId, ct))
                throw new BadRequestException("Filial tapılmadı.");
        }

        await _repository.ReplaceProductBranchPricesAsync(
            companyId, command.ProductId, items.Select(i => (i.BranchId, Math.Round(i.SalePrice, 2, MidpointRounding.AwayFromZero))).ToList(), ct);
        return items;
    }
}
