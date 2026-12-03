using Domain.Enums;
using Domain.Common;

namespace Domain.Entities;

public class Printer : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;

    public string Name { get; set; } = default!;
    public int StationTypeId { get; set; }
    public PrinterStationType StationType { get; set; } = default!;
    public string IpAddress { get; set; } = default!;
    public int Port { get; set; } = 9100;
    public PrinterLanguage Language { get; set; } = PrinterLanguage.EscPos;
    /// <summary>A cash drawer is plugged into this printer: it opens when a receipt is printed.</summary>
    public bool OpensDrawer { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsPrimary { get; set; }

    /// <summary>Chief (head chef) printer — receives a copy of every kitchen ticket when the
    /// company's ChiefPrint setting is on. At most one per branch.</summary>
    public bool IsChiefPrinter { get; set; }
}
