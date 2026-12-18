namespace Domain.Constants;

/// <summary>How a printer installed in Windows (found by name, with no network address) is written where a network address is expected.</summary>
public static class WindowsPrinterAddress
{
    public const string Prefix = "windows:";

    public static bool IsWindows(string? address) =>
        address != null && address.StartsWith(Prefix, StringComparison.Ordinal);

    public static string NameOf(string address) => address[Prefix.Length..];
}
