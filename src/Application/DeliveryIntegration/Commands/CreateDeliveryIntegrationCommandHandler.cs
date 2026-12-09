using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.DeliveryIntegration.Dtos;
using MediatR;

namespace Application.DeliveryIntegration.Commands;

public class CreateDeliveryIntegrationCommandHandler : IRequestHandler<CreateDeliveryIntegrationCommand, DeliveryIntegrationResponse>
{
    private readonly IDeliveryIntegrationRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreateDeliveryIntegrationCommandHandler(
        IDeliveryIntegrationRepository repository,
        IRestaurantRepository restaurantRepository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _currentUserService = currentUserService;
    }

    public async Task<DeliveryIntegrationResponse> Handle(CreateDeliveryIntegrationCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        // the SuperAdmin in the all-companies view has no company of their own: the branch decides it
        companyId = restaurant.CompanyId;

        var name = dto.Name.Trim();
        if (await _repository.ExistsByNameAsync(dto.RestaurantId, name, null, cancellationToken))
            throw new BadRequestException("Bu adda çatdırılma inteqrasiyası artıq mövcuddur.");

        var integration = new Domain.Entities.DeliveryIntegration
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = name,
            Provider = dto.Provider,
            ExternalVenueId = string.IsNullOrWhiteSpace(dto.ExternalVenueId) ? null : dto.ExternalVenueId.Trim(),
            ApiKey = string.IsNullOrWhiteSpace(dto.ApiKey) ? null : dto.ApiKey.Trim(),
            WebhookSecret = string.IsNullOrWhiteSpace(dto.WebhookSecret) ? null : dto.WebhookSecret.Trim(),
            IsActive = dto.IsActive
        };

        await _repository.AddAsync(integration, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(integration);
    }

    /// <summary>"••••a1b2" — enough to recognise a secret, nothing that can be used. Short secrets show no characters at all.</summary>
    internal static string? Hint(string? secret) =>
        string.IsNullOrEmpty(secret) ? null : secret.Length >= 8 ? "••••" + secret[^4..] : "••••";

    internal static DeliveryIntegrationResponse Map(Domain.Entities.DeliveryIntegration d) => new()
    {
        Id = d.Id,
        RestaurantId = d.RestaurantId,
        Name = d.Name,
        Provider = d.Provider,
        ExternalVenueId = d.ExternalVenueId,
        HasApiKey = !string.IsNullOrEmpty(d.ApiKey),
        ApiKeyHint = Hint(d.ApiKey),
        HasWebhookSecret = !string.IsNullOrEmpty(d.WebhookSecret),
        WebhookSecretHint = Hint(d.WebhookSecret),
        IsActive = d.IsActive
    };
}
