namespace Application.RestaurantSection.Dtos;

public class SetPosTileSizeRequest
{
    /// <summary>0.5–1.5; null: fit every table of the hall on the POS screen.</summary>
    public decimal? Size { get; set; }
}
