using Domain.Enums;
namespace Application.Printer.Dtos;

public class CreatePrinterRequest
{
    public int RestaurantId { get; set; }
    public string Name { get; set; } = default!;
    public int StationTypeId { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    /// <summary>The printer's Windows name, instead of a network address (a USB printer on the server).</summary>
    public string? WindowsName { get; set; }
    public int Port { get; set; } = 9100;
    public bool IsActive { get; set; } = true;
    public bool IsPrimary { get; set; }
    public bool IsChiefPrinter { get; set; }
    public PrinterLanguage Language { get; set; } = PrinterLanguage.EscPos;
    public bool OpensDrawer { get; set; }
}
