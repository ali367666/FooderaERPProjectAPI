using DeviceAgent.Options;

namespace DeviceAgent.Bridges;

public interface IDeviceBridge
{
    Task HandleAsync(Stream network, BridgeOptions bridge, CancellationToken ct);
}
