namespace DeviceAgent.Options;

public class AgentOptions
{
    /// <summary>Addresses allowed to use the bridges: the server and the tills. Everything else is refused.</summary>
    public List<string> AllowedClients { get; set; } = new();
    public List<BridgeOptions> Bridges { get; set; } = new();
}
