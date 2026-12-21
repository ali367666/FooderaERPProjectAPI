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
    /// <summary>Empty for a printer reached by its Windows name (a USB printer installed on the restaurant's server).</summary>
    public string IpAddress { get; set; } = string.Empty;
    /// <summary>The name of the printer in Windows; set instead of the network address for a printer that has none.</summary>
    public string? WindowsName { get; set; }
    /// <summary>Where the print service sends the job: the network address, or the Windows name marked as such.</summary>
    public string PrintAddress => string.IsNullOrWhiteSpace(WindowsName)
        ? IpAddress
        : Constants.WindowsPrinterAddress.Prefix + WindowsName;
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
