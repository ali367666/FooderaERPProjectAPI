namespace Application.Common.Interfaces.Abstracts.İnterfaces;

public class DiscoveredPrinter
{
    public string Name { get; set; } = default!;
    /// <summary>Null for a locally attached (USB) printer — it can't be reached over the network.</summary>
    public string? IpAddress { get; set; }
    /// <summary>The printer's name in Windows (set for a printer installed on this computer).</summary>
    public string? WindowsName { get; set; }
    public int Port { get; set; } = 9100;
    /// <summary>"installed" (printer installed on this computer) or "network" (found on the LAN).</summary>
    public string Source { get; set; } = default!;
}
