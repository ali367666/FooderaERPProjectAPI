using Domain.Common;

namespace Domain.Entities.Sync;

/// <summary>Cloud: a restaurant's own server paired with one branch.</summary>
public class BranchServer : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;
    public string Name { get; set; } = default!;

    /// <summary>SHA-256 of the token the server signs in with; the token itself is kept only by that server.</summary>
    public string TokenHash { get; set; } = default!;

    public bool IsActive { get; set; } = true;
    public DateTime? LastSeenAtUtc { get; set; }
}
