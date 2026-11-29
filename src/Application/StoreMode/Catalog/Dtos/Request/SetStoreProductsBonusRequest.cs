namespace Application.StoreMode.Catalog.Dtos.Request;

public class SetStoreProductsBonusRequest
{
    /// <summary>The products to change. Left out, every product matching <see cref="Term"/> and <see cref="CategoryId"/> is changed.</summary>
    public List<int>? ProductIds { get; set; }

    public string? Term { get; set; }
    public int? CategoryId { get; set; }

    /// <summary>False: these products earn no bonus. True: they earn it again.</summary>
    public bool EarnsBonus { get; set; }
}
