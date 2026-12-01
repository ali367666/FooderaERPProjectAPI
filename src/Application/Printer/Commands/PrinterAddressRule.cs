using System.Net;
using System.Net.Sockets;

namespace Application.Printer.Commands;

internal static class PrinterAddressRule
{
    public const string AddressMessage = "Printerin IP ünvanı düzgün deyil.";
    public const string PortMessage = "Port 1 ilə 65535 arasında olmalıdır.";

    /// <summary>A full IPv4/IPv6 address, or a network host name such as "kitchen-printer".</summary>
    public static bool IsValid(string? address)
    {
        var value = address?.Trim();
        if (string.IsNullOrEmpty(value))
            return false;

        // IPAddress.TryParse accepts shortened forms such as "192.168.1", so IPv4 must have four parts.
        if (IPAddress.TryParse(value, out var ip))
            return ip.AddressFamily != AddressFamily.InterNetwork || value.Split('.').Length == 4;

        return value.Any(char.IsLetter) && Uri.CheckHostName(value) == UriHostNameType.Dns;
    }
}
