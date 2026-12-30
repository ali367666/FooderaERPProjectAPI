namespace Application.Sync.Dtos.Request;

/// <summary>One changed row as it is now.</summary>
public class UploadChange
{
    public string Table { get; set; } = default!;
    public int Id { get; set; }

    /// <summary>The row as JSON; null when it was deleted.</summary>
    public string? Row { get; set; }

    /// <summary>A change of the menu or the halls made on the restaurant's server without the cloud.</summary>
    public bool Edit { get; set; }
}
