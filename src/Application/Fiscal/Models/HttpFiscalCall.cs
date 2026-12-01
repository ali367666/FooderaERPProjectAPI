namespace Application.Fiscal.Models;

public class HttpFiscalCall
{
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = "POST";
    public string? Body { get; set; }
    /// <summary>Dot path in the JSON answer that must equal <see cref="SuccessValue"/>; empty means any 2xx answer is success.</summary>
    public string? SuccessPath { get; set; }
    public string? SuccessValue { get; set; }
    public string? ReceiptNoPath { get; set; }
    public string? ErrorPath { get; set; }
}
