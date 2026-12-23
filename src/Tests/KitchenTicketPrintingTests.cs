using System.Net;
using System.Net.Sockets;
using System.Text;
using Infrastructure.Services;
using Infrastructure.Services.Printing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

/// <summary>
/// A kitchen ticket is text built on the server. On a receipt printer it must go as a picture, like the customer receipt:
/// sent as UTF-8 text, "ə" (C9 99) or "ş" (C5 9F) is read by a printer in a Chinese code page as one Chinese character.
/// </summary>
public class KitchenTicketPrintingTests
{
    private const string Ticket = "MƏTBƏX\nŞEF NÜSXƏSİ\nMasa: Bağ 3\n2 x Çığır kababı\n1 x Göyərti, ölçülü düşbərə\n";

    [Fact]
    public void The_azerbaijani_letters_are_drawn_on_this_computer()
    {
        var image = TextRasterizer.Render(Ticket, TextRasterizer.Width80);

        Assert.NotNull(image);
        Assert.Contains(image!.Value.Bits, b => b != 0);
    }

    [Fact]
    public async Task A_kitchen_ticket_reaches_a_receipt_printer_as_a_picture_and_not_as_utf8_text()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var received = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var buffer = new MemoryStream();
            await client.GetStream().CopyToAsync(buffer);
            return buffer.ToArray();
        });

        await new NetworkPrinterService(NullLogger<NetworkPrinterService>.Instance)
            .PrintAsync("127.0.0.1", port, Ticket, CancellationToken.None);
        var job = await received;
        listener.Stop();

        // ESC @, then GS v 0 (a raster image) with the 80 mm width: 576 dots = 72 bytes a row.
        Assert.Equal(new byte[] { 0x1B, 0x40, 0x1D, 0x76, 0x30, 0x00, 72, 0 }, job[..8]);
        Assert.DoesNotContain("Masa", Encoding.Latin1.GetString(job));
    }
}
