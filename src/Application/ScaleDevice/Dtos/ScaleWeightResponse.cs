namespace Application.ScaleDevice.Dtos;

public class ScaleWeightResponse
{
    public decimal Weight { get; set; }
    /// <summary>What the scale sent, for setting up the reading rule.</summary>
    public string Raw { get; set; } = default!;
}
