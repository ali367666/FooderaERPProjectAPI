using DeviceAgent.Options;
using DeviceAgent.Printing;

namespace DeviceAgent.Bridges;

/// <summary>Collects what is sent to the port and prints it as it is on a Windows printer (USB or any other).</summary>
public class PrinterBridge : IDeviceBridge
{
    private const int MaxJobBytes = 10_000_000;

    private readonly RawPrinter _printer;

    public PrinterBridge(RawPrinter printer)
    {
        _printer = printer;
    }

    public async Task HandleAsync(Stream network, BridgeOptions bridge, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(bridge.PrinterName))
            throw new InvalidOperationException("PrinterName is not set for this bridge.");

        using var job = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await network.ReadAsync(buffer, ct)) > 0)
        {
            if (job.Length + read > MaxJobBytes)
                throw new InvalidOperationException("The print job is too large.");
            job.Write(buffer, 0, read);
        }

        if (job.Length > 0)
            _printer.Print(bridge.PrinterName, job.ToArray());
    }
}
