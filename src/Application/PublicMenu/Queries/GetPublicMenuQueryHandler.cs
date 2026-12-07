using Microsoft.Extensions.Logging;
using System.Text.Json;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.PublicMenu.Dtos;
using Application.PublicMenu.Services;
using MediatR;

namespace Application.PublicMenu.Queries;

public class GetPublicMenuQueryHandler : IRequestHandler<GetPublicMenuQuery, PublicMenuResponse?>
{
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly IQrMenuRepository _qrMenuRepository;
    private readonly IPublicMenuBuilder _menuBuilder;

    private readonly ILogger<GetPublicMenuQueryHandler> _logger;

    public GetPublicMenuQueryHandler(
        IRestaurantRepository restaurantRepository,
        ICompanySettingsRepository companySettingsRepository,
        IQrMenuRepository qrMenuRepository,
        IPublicMenuBuilder menuBuilder,
        ILogger<GetPublicMenuQueryHandler> logger)
    {
        _logger = logger;
        _restaurantRepository = restaurantRepository;
        _companySettingsRepository = companySettingsRepository;
        _qrMenuRepository = qrMenuRepository;
        _menuBuilder = menuBuilder;
    }

    public async Task<PublicMenuResponse?> Handle(GetPublicMenuQuery request, CancellationToken cancellationToken)
    {
        var restaurant = await _restaurantRepository.GetByIdAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null)
            return null;

        var companyId = restaurant.CompanyId;
        var settings = await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);

        // The published menu when there is one (products added or re-priced since stay hidden until the
        // next publish); a branch that never published still shows its live menu.
        var snapshot = await _qrMenuRepository.GetSnapshotAsync(request.RestaurantId, cancellationToken);
        var categories = snapshot is null
            ? await _menuBuilder.BuildCategoriesAsync(companyId, cancellationToken, request.RestaurantId)
            : JsonSerializer.Deserialize<List<PublicMenuCategoryResponse>>(snapshot.MenuJson) ?? new();

        // Stock changes by the minute, so availability is always read live.
        var outOfStockIds = await _menuBuilder.GetOutOfStockMenuItemIdsAsync(companyId, request.RestaurantId, cancellationToken);
        foreach (var item in categories.SelectMany(c => c.Items))
            item.IsAvailable = !outOfStockIds.Contains(item.Id);

        // A table's own QR carries its token; an unknown token just shows the plain menu.
        var table = string.IsNullOrWhiteSpace(request.TableToken)
            ? null
            : await _qrMenuRepository.FindTableByTokenAsync(request.RestaurantId, request.TableToken.Trim(), cancellationToken);

        try
        {
            await _qrMenuRepository.AddScanAsync(
                new Domain.Entities.QrMenuScan { RestaurantId = restaurant.Id, TableId = table?.Id }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Counting must never stop a guest from seeing the menu.
            _logger.LogWarning(ex, "QR menu view was not recorded. RestaurantId: {RestaurantId}", restaurant.Id);
        }

        return new PublicMenuResponse
        {
            RestaurantId = restaurant.Id,
            RestaurantName = restaurant.Name,
            LogoUrl = settings?.LoginLogoUrl,
            Slogan = settings?.Slogan,
            ProductColor = settings?.ProductColor,
            ContactPhoneNumber = settings?.ContactPhoneNumber,
            SocialLinks = settings?.SocialLinks,
            TableName = table?.Name,
            TableToken = table?.QrToken,
            Categories = categories
        };
    }
}
