using Domain.Common;

namespace Domain.Entities.Sync;

/// <summary>Cloud: one-time code that pairs a restaurant's own server with a branch.</summary>
public class BranchPairingCode : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;

    /// <summary>SHA-256 of the code; the plain code is shown once.</summary>
    public string CodeHash { get; set; } = default!;

    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
    public int? BranchServerId { get; set; }
}
