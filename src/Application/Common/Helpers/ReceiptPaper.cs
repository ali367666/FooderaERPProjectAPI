namespace Application.Common.Helpers;

/// <summary>The printable width, in printer dots, of the paper chosen in the settings (80 or 58 mm).</summary>
public static class ReceiptPaper
{
    public static int WidthDots(int? paperWidthMm) => paperWidthMm == 58 ? 384 : 576;
}
