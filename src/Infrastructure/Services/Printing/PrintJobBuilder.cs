using System.Text;
using Domain.Enums;

namespace Infrastructure.Services.Printing;

/// <summary>Turns text or a 1-bit image (MSB first, 1 = black) into the bytes of the printer's language.</summary>
public static class PrintJobBuilder
{
    // Many receipt printers buffer a limited image height per GS v 0 command, so tall receipts go in bands.
    private const int RasterBandHeight = 256;
    private const int DotsPerMm = 8;
    private const int TextLineDots = 32;

    private static readonly byte[] Reset = { 0x1B, 0x40 };
    private static readonly byte[] PartialCut = { 0x1D, 0x56, 0x42, 0x00 };
    // ESC p 0: a pulse on the drawer connector of the printer.
    private static readonly byte[] DrawerPulse = { 0x1B, 0x70, 0x00, 0x19, 0xFA };

    public static byte[] Text(PrinterLanguage language, string content)
    {
        var job = new MemoryStream();
        var lines = content.Replace("\r", string.Empty).Split('\n');

        switch (language)
        {
            case PrinterLanguage.Zpl:
                Write(job, $"^XA^CI28^LL{(lines.Length + 1) * TextLineDots}");
                for (var i = 0; i < lines.Length; i++)
                {
                    // ^ and ~ start a command in ZPL.
                    var line = lines[i].Replace('^', ' ').Replace('~', ' ');
                    Write(job, $"^FO16,{16 + i * TextLineDots}^A0N,28,28^FD{line}^FS");
                }
                Write(job, "^XZ");
                break;

            case PrinterLanguage.Tspl:
                Write(job, $"SIZE 80 mm,{(lines.Length + 1) * TextLineDots / DotsPerMm} mm\r\nCODEPAGE UTF-8\r\nCLS\r\n");
                for (var i = 0; i < lines.Length; i++)
                    Write(job, $"TEXT 16,{16 + i * TextLineDots},\"3\",0,1,1,\"{lines[i].Replace('"', '\'')}\"\r\n");
                Write(job, "PRINT 1,1\r\n");
                break;

            default:
                Write(job, content + "\n\n\n");
                job.Write(PartialCut);
                break;
        }

        return job.ToArray();
    }

    public static byte[] Raster(
        PrinterLanguage language, int widthDots, int height, byte[] bits, string? trailer, bool openDrawer)
    {
        var job = new MemoryStream();
        var bytesPerRow = widthDots / 8;

        switch (language)
        {
            case PrinterLanguage.Zpl:
                var total = bytesPerRow * height;
                Write(job, $"^XA^PW{widthDots}^LL{height}^FO0,0^GFA,{total},{total},{bytesPerRow},");
                Write(job, Convert.ToHexString(bits));
                Write(job, "^FS^XZ");
                break;

            case PrinterLanguage.Tspl:
                Write(job, $"SIZE {widthDots / DotsPerMm} mm,{(height + DotsPerMm - 1) / DotsPerMm} mm\r\nCLS\r\n");
                Write(job, $"BITMAP 0,0,{bytesPerRow},{height},0,");
                // In TSPL a zero bit is black.
                job.Write(bits.Select(b => (byte)~b).ToArray());
                Write(job, "\r\nPRINT 1,1\r\n");
                break;

            default:
                job.Write(Reset);
                if (openDrawer)
                    job.Write(DrawerPulse);
                for (var top = 0; top < height; top += RasterBandHeight)
                {
                    var rows = Math.Min(RasterBandHeight, height - top);
                    // GS v 0 m xL xH yL yH — m = 0 (normal size), x in bytes, y in dots
                    job.Write(new byte[]
                    {
                        0x1D, 0x76, 0x30, 0x00,
                        (byte)(bytesPerRow & 0xFF), (byte)(bytesPerRow >> 8),
                        (byte)(rows & 0xFF), (byte)(rows >> 8),
                    });
                    job.Write(bits, top * bytesPerRow, rows * bytesPerRow);
                }
                if (!string.IsNullOrEmpty(trailer))
                    Write(job, trailer);
                // Feed past the cutter, then cut.
                Write(job, "\n\n\n");
                job.Write(PartialCut);
                break;
        }

        return job.ToArray();
    }

    private static void Write(Stream job, string text) => job.Write(Encoding.UTF8.GetBytes(text));
}
