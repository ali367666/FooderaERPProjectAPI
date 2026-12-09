using System.Text;
using Domain.Enums;
using Infrastructure.Services.Printing;
using Xunit;

namespace Tests;

/// <summary>The bytes sent to the receipt and label printers.</summary>
public class PrintJobBuilderTests
{
    private static string Ascii(byte[] bytes) => Encoding.UTF8.GetString(bytes);

    private static int IndexOf(byte[] data, byte[] pattern, int from = 0)
    {
        for (var i = from; i <= data.Length - pattern.Length; i++)
            if (data.AsSpan(i, pattern.Length).SequenceEqual(pattern)) return i;
        return -1;
    }

    private static readonly byte[] Cut = { 0x1D, 0x56, 0x42, 0x00 };
    private static readonly byte[] Drawer = { 0x1B, 0x70, 0x00, 0x19, 0xFA };

    [Fact]
    public void A_receipt_text_ends_with_a_feed_and_a_cut()
    {
        var job = PrintJobBuilder.Text(PrinterLanguage.EscPos, "Salam");

        Assert.StartsWith("Salam\n\n\n", Ascii(job));
        Assert.True(job.AsSpan(job.Length - 4).SequenceEqual(Cut));
    }

    [Fact]
    public void A_zebra_label_cannot_be_broken_by_command_characters_in_the_text()
    {
        var text = Ascii(PrintJobBuilder.Text(PrinterLanguage.Zpl, "a^XZb~DGc\r\nikinci"));

        Assert.StartsWith("^XA", text);
        Assert.EndsWith("^XZ", text);
        Assert.Equal(1, text.Split("^XZ").Length - 1);              // only the closing one
        Assert.DoesNotContain("~", text);
        Assert.Contains("^FDa XZb DGc^FS", text);
        Assert.Contains("^FDikinci^FS", text);
        Assert.Contains("^LL96", text);                              // two lines plus a margin line, 32 dots each
    }

    [Fact]
    public void A_tsc_label_cannot_be_broken_by_a_quote_in_the_text()
    {
        var text = Ascii(PrintJobBuilder.Text(PrinterLanguage.Tspl, "6\" boru"));

        Assert.Contains("\"6' boru\"", text);
        Assert.EndsWith("PRINT 1,1\r\n", text);
        Assert.Contains("SIZE 80 mm,8 mm", text);
    }

    [Fact]
    public void A_small_receipt_image_is_one_band_with_the_right_size_header()
    {
        var bits = new byte[8 * 10];                                 // 64 dots wide, 10 rows
        bits[0] = 0xFF;

        var job = PrintJobBuilder.Raster(PrinterLanguage.EscPos, 64, 10, bits, null, openDrawer: false);

        Assert.True(job.AsSpan(0, 2).SequenceEqual(new byte[] { 0x1B, 0x40 }));
        var header = IndexOf(job, new byte[] { 0x1D, 0x76, 0x30, 0x00 });
        Assert.Equal(2, header);
        Assert.Equal(new byte[] { 8, 0, 10, 0 }, job.AsSpan(header + 4, 4).ToArray());
        Assert.Equal(0xFF, job[header + 8]);
        Assert.Equal(-1, IndexOf(job, Drawer));
        Assert.True(job.AsSpan(job.Length - 4).SequenceEqual(Cut));
    }

    [Fact]
    public void A_tall_receipt_is_sent_in_bands_of_256_rows_with_all_the_rows()
    {
        const int height = 600;
        var bits = new byte[8 * height];
        for (var i = 0; i < bits.Length; i++) bits[i] = (byte)(i % 251);

        var job = PrintJobBuilder.Raster(PrinterLanguage.EscPos, 64, height, bits, null, false);

        var rows = new List<int>();
        for (var at = IndexOf(job, new byte[] { 0x1D, 0x76, 0x30, 0x00 }); at >= 0;
             at = IndexOf(job, new byte[] { 0x1D, 0x76, 0x30, 0x00 }, at + 8 + rows.Last() * 8))
            rows.Add(job[at + 6] | (job[at + 7] << 8));

        Assert.Equal(new[] { 256, 256, 88 }, rows);
    }

    [Fact]
    public void The_drawer_pulse_comes_only_when_asked_for_and_the_trailer_is_printed_before_the_cut()
    {
        var bits = new byte[8];

        var with = PrintJobBuilder.Raster(PrinterLanguage.EscPos, 64, 1, bits, "QR-KOD", openDrawer: true);

        Assert.Equal(2, IndexOf(with, Drawer));
        Assert.True(IndexOf(with, Encoding.UTF8.GetBytes("QR-KOD")) < with.Length - 4);
        Assert.True(with.AsSpan(with.Length - 4).SequenceEqual(Cut));
    }

    [Fact]
    public void A_zebra_image_carries_its_bytes_as_hex_and_a_tsc_image_inverts_them()
    {
        var bits = new byte[] { 0xF0, 0x0F, 0xAA, 0x55, 0x00, 0xFF, 0x01, 0x80 };

        var zpl = Ascii(PrintJobBuilder.Raster(PrinterLanguage.Zpl, 64, 1, bits, null, false));
        var tspl = PrintJobBuilder.Raster(PrinterLanguage.Tspl, 64, 1, bits, null, false);

        Assert.Contains("^PW64^LL1^FO0,0^GFA,8,8,8,F00FAA5500FF0180^FS^XZ", zpl);
        var start = IndexOf(tspl, Encoding.UTF8.GetBytes("BITMAP 0,0,8,1,0,")) + "BITMAP 0,0,8,1,0,".Length;
        Assert.Equal(new byte[] { 0x0F, 0xF0, 0x55, 0xAA, 0xFF, 0x00, 0xFE, 0x7F }, tspl.AsSpan(start, 8).ToArray());
    }
}
