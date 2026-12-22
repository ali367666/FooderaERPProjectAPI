using Infrastructure.Services.Printing;
using Domain.Enums;
using System.Net.Sockets;
using System.Text;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

public class NetworkPrinterService : INetworkPrinterService
{
    private const int ConnectTimeoutMs = 5000;

    private readonly ILogger<NetworkPrinterService> _logger;

    public NetworkPrinterService(ILogger<NetworkPrinterService> logger)
    {
        _logger = logger;
    }

    public Task PrintAsync(string ipAddress, int port, string content, CancellationToken cancellationToken,
        PrinterLanguage language = PrinterLanguage.EscPos, int widthDots = 576) =>
        SendAsync(ipAddress, port, TextJob(language, content, widthDots), cancellationToken);

    /// <summary>A receipt printer gets the text as a picture (see <see cref="TextRasterizer"/>); label printers read UTF-8.</summary>
    private byte[] TextJob(PrinterLanguage language, string content, int widthDots)
    {
        if (language == PrinterLanguage.EscPos)
        {
            try
            {
                if (TextRasterizer.Render(content, widthDots) is { } image)
                    return PrintJobBuilder.Raster(language, widthDots, image.Height, image.Bits, trailer: null, openDrawer: false);
                _logger.LogWarning("Azərbaycan hərfləri olan şrift tapılmadı, çek mətn kimi göndərilir.");
            }
            catch (Exception ex)
            {
                // A ticket with wrong letters is better than none.
                _logger.LogWarning(ex, "Çek şəkil kimi hazırlanmadı, mətn kimi göndərilir.");
            }
        }

        return PrintJobBuilder.Text(language, content);
    }

    public Task PrintRasterAsync(string ipAddress, int port, int widthDots, int height, byte[] bits, string? trailer,
        CancellationToken cancellationToken, PrinterLanguage language = PrinterLanguage.EscPos, bool openDrawer = false) =>
        SendAsync(ipAddress, port,
            PrintJobBuilder.Raster(language, widthDots, height, bits, trailer, openDrawer), cancellationToken);

    private async Task SendAsync(string ipAddress, int port, byte[] job, CancellationToken cancellationToken)
    {
        // A printer with no network address is reached through Windows by its name (the USB printer of the restaurant's server).
        if (Domain.Constants.WindowsPrinterAddress.IsWindows(ipAddress))
        {
            var name = Domain.Constants.WindowsPrinterAddress.NameOf(ipAddress);
            try
            {
                await Task.Run(() => new WindowsRawPrinter().Print(name, job), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Printerə çap göndərilmədi. Windows adı: {Name}", name);
                throw new Exception($"Printerə çap göndərilmədi ({name}). Printerin bu kompüterdə quraşdırıldığını və işə qoşulduğunu yoxlayın.", ex);
            }
            return;
        }

        using var client = new TcpClient();

        try
        {
            var connectTask = client.ConnectAsync(ipAddress, port, cancellationToken).AsTask();
            var completed = await Task.WhenAny(connectTask, Task.Delay(ConnectTimeoutMs, cancellationToken));
            if (completed != connectTask || !client.Connected)
                throw new Exception($"Printerə qoşulmaq mümkün olmadı ({ipAddress}:{port}).");

            await using var stream = client.GetStream();
            await stream.WriteAsync(job, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Printerə çap göndərilmədi. IP: {IpAddress}, Port: {Port}", ipAddress, port);
            throw new Exception($"Printerə qoşulmaq mümkün olmadı ({ipAddress}:{port}).", ex);
        }
    }
}
