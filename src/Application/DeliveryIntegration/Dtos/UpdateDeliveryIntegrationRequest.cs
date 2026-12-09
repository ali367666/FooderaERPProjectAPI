using Domain.Enums;

namespace Application.DeliveryIntegration.Dtos;

public class UpdateDeliveryIntegrationRequest
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public DeliveryProvider Provider { get; set; } = DeliveryProvider.Wolt;
    public string? ExternalVenueId { get; set; }
    public string? ApiKey { get; set; }
    public string? WebhookSecret { get; set; }

    /// <summary>A blank key or secret keeps the saved one; these remove it.</summary>
    public bool ClearApiKey { get; set; }
    public bool ClearWebhookSecret { get; set; }
    public bool IsActive { get; set; } = true;
}
