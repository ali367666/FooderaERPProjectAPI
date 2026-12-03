using Domain.Enums;

namespace Application.FiscalDevice.Dtos;

public class FiscalDeviceCheckResponse
{
    public bool Connected { get; set; }
    public StoreFiscalStatus Status { get; set; }
    public string? Message { get; set; }
}
