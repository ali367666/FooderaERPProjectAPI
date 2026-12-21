namespace Application.RestaurantSection.Dtos;

/// <summary>Size of the table tiles in the POS's "Hamısı" (every hall) view of a branch; null fits every table on the screen.</summary>
public class PosAllHallsTileSizeDto
{
    public int RestaurantId { get; set; }
    public decimal? Size { get; set; }
}
