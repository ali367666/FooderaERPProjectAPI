using System.IO.Ports;
using DeviceAgent.Options;

namespace DeviceAgent.Bridges;

/// <summary>Joins a network connection to a serial (COM or USB-serial) device, such as a scale, in both directions.</summary>
public class SerialBridge : IDeviceBridge
{
    public async Task HandleAsync(Stream network, BridgeOptions bridge, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(bridge.PortName))
            throw new InvalidOperationException("PortName is not set for this bridge.");

        using var port = new SerialPort(
            bridge.PortName, bridge.BaudRate, bridge.Parity, bridge.DataBits, bridge.StopBits);
        port.Open();
        port.DiscardInBuffer();

        using var finished = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var toDevice = CopyAsync(network, port.BaseStream, finished.Token);
        var fromDevice = ReadSerialAsync(port, network, finished.Token);

        // The caller hanging up ends the exchange.
        await toDevice;
        finished.Cancel();
        await fromDevice;
    }

    private static async Task CopyAsync(Stream from, Stream to, CancellationToken ct)
    {
        try
        {
            await from.CopyToAsync(to, ct);
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
        }
    }

    /// <summary>Polls the port: a pending read on a Windows serial stream does not stop when cancelled.</summary>
    private static async Task ReadSerialAsync(SerialPort port, Stream network, CancellationToken ct)
    {
        var buffer = new byte[1024];
        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (port.BytesToRead > 0)
                {
                    var read = port.Read(buffer, 0, Math.Min(buffer.Length, port.BytesToRead));
                    await network.WriteAsync(buffer.AsMemory(0, read), ct);
                }
                else
                {
                    await Task.Delay(20, ct);
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
        }
    }
}
