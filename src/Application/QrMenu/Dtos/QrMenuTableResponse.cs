namespace Application.QrMenu.Dtos;

public class QrMenuTableResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public int? SectionId { get; set; }
    public string? SectionName { get; set; }

    /// <summary>Goes into this table's QR link as <c>?t={qrToken}</c>.</summary>
    public string QrToken { get; set; } = default!;

    /// <summary>The path this table's QR code opens; it identifies the table, so an order made from it can be tied to the table.</summary>
    public string MenuPath { get; set; } = default!;
    /// <summary>Openings of this table's code in the current month.</summary>
    public int ViewsThisMonth { get; set; }
}
