namespace Domain.Enums;

/// <summary>The command language a printer understands.</summary>
public enum PrinterLanguage
{
    /// <summary>Receipt printers.</summary>
    EscPos = 1,
    /// <summary>Zebra and compatible label printers.</summary>
    Zpl = 2,
    /// <summary>TSC and compatible label printers.</summary>
    Tspl = 3
}
