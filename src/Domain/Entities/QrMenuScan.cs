namespace Domain.Entities;

/// <summary>One opening of a branch's QR menu; <see cref="TableId"/> says which table's code was scanned.</summary>
public class QrMenuScan
{
    public long Id { get; set; }
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;
    /// <summary>Null for the branch's general code. Kept without a relation, so deleting a table keeps its history.</summary>
    public int? TableId { get; set; }
    public DateTime ScannedAtUtc { get; set; } = DateTime.UtcNow;
}
