using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;

namespace Infrastructure.Services;

public class TcpScaleReader : IScaleReader
{
    private const int MaxAnswerBytes = 4096;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(4);

    public async Task<string> ReadAsync(
        string host, int port, string? command, Func<string, bool> isComplete, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(Timeout);
        var answer = new StringBuilder();

        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(host, port, deadline.Token);
            await using var stream = client.GetStream();

            if (!string.IsNullOrEmpty(command))
                await stream.WriteAsync(Encoding.Latin1.GetBytes(Unescape(command)), deadline.Token);

            var buffer = new byte[256];
            while (answer.Length < MaxAnswerBytes)
            {
                var read = await stream.ReadAsync(buffer, deadline.Token);
                if (read == 0)
                    break;

                answer.Append(Encoding.Latin1.GetString(buffer, 0, read));
                if (isComplete(answer.ToString()))
                    break;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Some scales keep the line open: whatever arrived in time is the answer.
            if (answer.Length == 0)
                throw new BadRequestException($"Tərəzi cavab vermədi ({host}:{port}).");
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new BadRequestException($"Tərəziyə qoşulmaq mümkün olmadı ({host}:{port}).");
        }

        return answer.ToString();
    }

    /// <summary>\r, \n, \t and \x05 written in the settings become the characters themselves.</summary>
    private static string Unescape(string command) =>
        Regex.Replace(command, @"\\(r|n|t|x[0-9a-fA-F]{2})", m => m.Groups[1].Value switch
        {
            "r" => "\r",
            "n" => "\n",
            "t" => "\t",
            var hex => ((char)int.Parse(hex[1..], NumberStyles.HexNumber)).ToString()
        });
}
