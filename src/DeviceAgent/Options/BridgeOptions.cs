using System.IO.Ports;

namespace DeviceAgent.Options;

/// <summary>One device of this computer offered on a network port.</summary>
public class BridgeOptions
{
    public BridgeType Type { get; set; }
    public int ListenPort { get; set; }

    /// <summary>For a printer: its name exactly as Windows shows it.</summary>
    public string? PrinterName { get; set; }

    /// <summary>For a serial device: COM3 and its line settings.</summary>
    public string? PortName { get; set; }
    public int BaudRate { get; set; } = 9600;
    public int DataBits { get; set; } = 8;
    public Parity Parity { get; set; } = Parity.None;
    public StopBits StopBits { get; set; } = StopBits.One;
}
