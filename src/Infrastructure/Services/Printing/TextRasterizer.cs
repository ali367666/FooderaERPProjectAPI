using SkiaSharp;

namespace Infrastructure.Services.Printing;

/// <summary>
/// Draws a text ticket as a 1-bit picture (MSB first, 1 = black). Receipt printers have no Azerbaijani letters in their
/// code pages ("ə" above all) and do not read UTF-8, so the letters are drawn here and sent as an image.
/// </summary>
public static class TextRasterizer
{
    /// <summary>Printable width of an 80 mm and of a 58 mm receipt printer.</summary>
    public const int Width80 = 576;
    public const int Width58 = 384;

    private const int Columns = 32;
    private const string Azerbaijani = "əƏğĞıİöÖüÜşŞçÇ";
    private static readonly string[] Families = { "Consolas", "DejaVu Sans Mono", "Courier New", "Liberation Mono" };

    /// <summary>Null when this computer has no font that can draw the letters; the caller then sends plain text.</summary>
    public static (int Height, byte[] Bits)? Render(string content, int widthDots)
    {
        using var typeface = FindTypeface();
        if (typeface is null)
            return null;

        // The ticket is written for 32 characters a line: the font is sized so that they fill the paper.
        using var font = new SKFont(typeface, 32) { Edging = SKFontEdging.Alias };
        font.Size *= widthDots / (float)Columns / font.MeasureText("0");
        var columns = Math.Max(1, (int)(widthDots / font.MeasureText("0") + 0.01f));

        var lines = content.Replace("\r", string.Empty).TrimEnd('\n').Split('\n')
            .SelectMany(line => Wrap(line, columns)).ToList();

        var lineHeight = (int)Math.Ceiling(font.Spacing);
        var height = lineHeight * lines.Count + lineHeight / 2;

        using var bitmap = new SKBitmap(widthDots, height, SKColorType.Gray8, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Black })
        {
            canvas.Clear(SKColors.White);
            for (var i = 0; i < lines.Count; i++)
                canvas.DrawText(lines[i], 0, lineHeight * i - font.Metrics.Ascent, font, paint);
        }

        var bytesPerRow = widthDots / 8;
        var bits = new byte[bytesPerRow * height];
        var pixels = bitmap.GetPixelSpan();
        for (var y = 0; y < height; y++)
            for (var x = 0; x < widthDots; x++)
                if (pixels[y * bitmap.RowBytes + x] < 128)
                    bits[y * bytesPerRow + x / 8] |= (byte)(0x80 >> (x % 8));

        return (height, bits);
    }

    private static SKTypeface? FindTypeface()
    {
        foreach (var family in Families)
            if (Usable(SKTypeface.FromFamilyName(family)) is { } typeface)
                return typeface;

        // The restaurant server runs the API as a service under its own restricted account, where asking the system for a font
        // by name can come back empty. The font files themselves can still be read, so they are opened directly.
        foreach (var file in FontFiles())
            if (File.Exists(file) && Usable(SKTypeface.FromFile(file)) is { } typeface)
                return typeface;

        return null;
    }

    /// <summary>An unknown family answers with a substitute: only a face that has every letter is taken.</summary>
    private static SKTypeface? Usable(SKTypeface? typeface)
    {
        if (typeface is not null && typeface.ContainsGlyphs(Azerbaijani))
            return typeface;
        typeface?.Dispose();
        return null;
    }

    private static IEnumerable<string> FontFiles()
    {
        if (OperatingSystem.IsWindows())
        {
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            if (string.IsNullOrEmpty(fonts))
                fonts = Path.Combine(Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows", "Fonts");
            yield return Path.Combine(fonts, "consola.ttf");
            yield return Path.Combine(fonts, "cour.ttf");
        }
        else
        {
            yield return "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf";
            yield return "/usr/share/fonts/truetype/liberation/LiberationMono-Regular.ttf";
            yield return "/usr/share/fonts/TTF/DejaVuSansMono.ttf";
        }
    }

    /// <summary>A line longer than the paper goes on below, indented, instead of being cut off.</summary>
    private static IEnumerable<string> Wrap(string line, int columns)
    {
        while (line.Length > columns)
        {
            var cut = line.LastIndexOf(' ', columns);
            if (cut <= 4)
                cut = columns;
            yield return line[..cut];
            line = "    " + line[cut..].TrimStart();
        }

        yield return line;
    }
}
