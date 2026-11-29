namespace Application.Analytics.Dtos;

/// <summary>A physical table of the floor plan with what it earned in the period (zero included), for the heat map.</summary>
public class SalesReportFloorTableDto
{
    public int TableId { get; set; }
    public string TableName { get; set; } = default!;
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = default!;
    public int? SectionId { get; set; }
    public string? SectionName { get; set; }
    public int Capacity { get; set; }
    public int PosX { get; set; }
    public int PosY { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Shape { get; set; } = "square";
    public int Rotation { get; set; }
    public int OrderCount { get; set; }
    public decimal Revenue { get; set; }
    /// <summary>Guests of the sittings where the number was entered.</summary>
    public int GuestCount { get; set; }
    /// <summary>Average guests per sitting against the capacity, 0–100; null when either is unknown.</summary>
    public decimal? OccupancyPercent { get; set; }
    /// <summary>High (half of the best table or more), Medium (a quarter or more), Low, or Empty.</summary>
    public string Heat { get; set; } = "Empty";
}
