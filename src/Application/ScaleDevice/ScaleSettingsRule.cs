using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Application.Common.Exceptions;

namespace Application.ScaleDevice;

public static class ScaleSettingsRule
{
    public static readonly string[] Columns = { "plu", "code", "name", "price", "priceMinor", "weightCode", "barcode" };
    private static readonly string[] Delimiters = { ";", ",", "|", "tab" };
    private static readonly string[] Extensions = { "csv", "txt" };

    public static void EnsureValid(
        string? columns, string? delimiter, string? extension, string? host, int? port, string? pattern)
    {
        if (!string.IsNullOrWhiteSpace(columns))
        {
            var unknown = columns.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(c => !Columns.Contains(c));
            if (unknown is not null)
                throw new BadRequestException(
                    $"\"{unknown}\" adlı sütun yoxdur. Mümkün sütunlar: {string.Join(", ", Columns)}.");
        }

        if (!string.IsNullOrEmpty(delimiter) && !Delimiters.Contains(delimiter))
            throw new BadRequestException("Ayırıcı ; , | və ya tab olmalıdır.");
        if (!string.IsNullOrWhiteSpace(extension) && !Extensions.Contains(extension))
            throw new BadRequestException("Fayl növü csv və ya txt olmalıdır.");
        if (!string.IsNullOrWhiteSpace(host) && !IsLocalNetworkAddress(host.Trim()))
            throw new BadRequestException("Tərəzinin ünvanı mağazanın daxili şəbəkəsindən olmalıdır (məs. 192.168.1.50).");
        if (port is < 1 or > 65535)
            throw new BadRequestException("Port 1 ilə 65535 arasında olmalıdır.");

        if (!string.IsNullOrWhiteSpace(pattern))
        {
            try
            {
                _ = new Regex(pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
            }
            catch (ArgumentException)
            {
                throw new BadRequestException("Çəkini oxuma qaydası (regex) düzgün deyil.");
            }
        }
    }

    /// <summary>
    /// A private IPv4 address. The server reads the answer back to the user, so it must not be pointed at itself or
    /// at an address on the internet.
    /// </summary>
    public static bool IsLocalNetworkAddress(string host)
    {
        if (host.Split('.').Length != 4 || !IPAddress.TryParse(host, out var ip)
            || ip.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
    }
}
