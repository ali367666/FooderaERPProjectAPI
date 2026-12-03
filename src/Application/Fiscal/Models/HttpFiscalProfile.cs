namespace Application.Fiscal.Models;

/// <summary>
/// How to talk to a register that has a web interface. In every URL, header and body these are replaced:
/// {{documentNo}}, {{total}}, {{originalReceiptNo}}, {{connection}}, {{lines}} and {{payments}} (JSON arrays).
/// </summary>
public class HttpFiscalProfile
{
    public Dictionary<string, string> Headers { get; set; } = new();
    public HttpFiscalCall? Sale { get; set; }
    public HttpFiscalCall? Return { get; set; }
    public HttpFiscalCall? Check { get; set; }
}
