using System.Net;
using System.Net.Sockets;
using DeviceAgent.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DeviceAgent.Bridges;

/// <summary>Listens on every configured port and hands allowed connections to the matching bridge.</summary>
public class BridgeHostService : BackgroundService
{
    private readonly AgentOptions _options;
    private readonly PrinterBridge _printers;
    private readonly SerialBridge _serial;
    private readonly ILogger<BridgeHostService> _logger;

    public BridgeHostService(
        IOptions<AgentOptions> options, PrinterBridge printers, SerialBridge serial, ILogger<BridgeHostService> logger)
    {
        _options = options.Value;
        _printers = printers;
        _serial = serial;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.Bridges.Count == 0)
        {
            _logger.LogWarning("No bridges in appsettings.json. Serial ports on this computer: {Ports}",
                string.Join(", ", System.IO.Ports.SerialPort.GetPortNames()));
            return;
        }

        await Task.WhenAll(_options.Bridges.Select(bridge => ListenAsync(bridge, stoppingToken)));
    }

    private async Task ListenAsync(BridgeOptions bridge, CancellationToken ct)
    {
        IDeviceBridge handler = bridge.Type == BridgeType.Serial ? _serial : _printers;
        var listener = new TcpListener(IPAddress.Any, bridge.ListenPort);

        try
        {
            listener.Start();
            _logger.LogInformation("Port {Port} → {Type} {Device}",
                bridge.ListenPort, bridge.Type, bridge.PrinterName ?? bridge.PortName);

            while (!ct.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(ct);
                // One at a time: a printer or serial line cannot serve two connections together.
                await ServeAsync(client, bridge, handler, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (SocketException ex)
        {
            _logger.LogError(ex, "Port {Port} cannot be opened.", bridge.ListenPort);
        }
        finally
        {
            listener.Stop();
        }
    }

    private async Task ServeAsync(TcpClient client, BridgeOptions bridge, IDeviceBridge handler, CancellationToken ct)
    {
        using (client)
        {
            var address = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
            if (address is null || !IsAllowed(address))
            {
                _logger.LogWarning("Refused a connection from {Address} on port {Port}.", address, bridge.ListenPort);
                return;
            }

            try
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                deadline.CancelAfter(TimeSpan.FromSeconds(30));
                await handler.HandleAsync(client.GetStream(), bridge, deadline.Token);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Port {Port} failed.", bridge.ListenPort);
            }
        }
    }

    private bool IsAllowed(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
            return true;

        var text = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        return _options.AllowedClients.Contains(text);
    }
}
