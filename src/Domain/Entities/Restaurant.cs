using Domain.Common;

namespace Domain.Entities;

public class Restaurant : CompanyEntity<int>
{
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    // Foreign key
    public int CompanyId { get; set; }

    // Navigation
    public Company Company { get; set; } = default!;

    public bool IsActive { get; set; } = true;

    /// <summary>The company's head-office seat, opened with the company so the POS, tables and store sales have a place to work. It is not a branch: branch pickers leave it out. One per company.</summary>
    public bool IsHeadOffice { get; set; }

    /// <summary>Size of the table tiles in the POS's "Hamısı" (every hall) view (0.5–1.5); null: fit every table on the screen. Each hall has its own (RestaurantSection.PosTileSize).</summary>
    public decimal? PosAllHallsTileSize { get; set; }
}
