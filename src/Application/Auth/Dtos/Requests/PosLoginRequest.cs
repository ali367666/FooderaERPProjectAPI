namespace Application.Auth.Dtos.Requests;

public sealed class PosLoginRequest
{
    public int CompanyId { get; set; }
    public int? RestaurantId { get; set; }
    public int? WorkstationId { get; set; }
    public string? Code { get; set; }
    public string? RfidCardId { get; set; }

    /// <summary>An id the device made for itself; wrong attempts are limited per terminal.</summary>
    public string? TerminalId { get; set; }
}
