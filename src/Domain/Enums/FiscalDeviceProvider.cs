namespace Domain.Enums;

public enum FiscalDeviceProvider
{
    Other = 1,
    TotalOmitech = 2,
    Smartfon = 3,
    Caspos = 4,
    /// <summary>Any register with a web (HTTP/JSON) interface, described in the device's settings instead of in code.</summary>
    CustomHttp = 5
}
