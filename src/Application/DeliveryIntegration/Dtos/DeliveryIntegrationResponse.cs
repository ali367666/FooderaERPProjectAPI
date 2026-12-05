using Domain.Enums;

namespace Application.DeliveryIntegration.Dtos;

public class DeliveryIntegrationResponse
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string Name { get; set; } = default!;
    public DeliveryProvider Provider { get; set; }
    public string? ExternalVenueId { get; set; }

    /// <summary>The secrets are never sent back — only whether one is saved and its last characters, to tell them apart.</summary>
    public bool HasApiKey { get; set; }
    public string? ApiKeyHint { get; set; }
    public bool HasWebhookSecret { get; set; }
    public string? WebhookSecretHint { get; set; }
    public bool IsActive { get; set; }
}
