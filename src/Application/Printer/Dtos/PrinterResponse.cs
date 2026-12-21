using Domain.Enums;
namespace Application.Printer.Dtos;

public class PrinterResponse
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string Name { get; set; } = default!;
    public int StationTypeId { get; set; }
    public string StationTypeName { get; set; } = default!;
    public string IpAddress { get; set; } = default!;
    public string? WindowsName { get; set; }
    public int Port { get; set; }
    public bool IsActive { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsChiefPrinter { get; set; }
    public PrinterLanguage Language { get; set; } = PrinterLanguage.EscPos;
    public bool OpensDrawer { get; set; }
}
