using System.Net;
using System.Net.NetworkInformation;

namespace API.Helpers;

/// <summary>Whether a request comes from the computer this program runs on, by localhost or by its own network address.</summary>
public static class ServerComputer
{
    public static bool Is(IPAddress? caller)
    {
        // Requests made inside the program (tests) have no address.
        if (caller is null)
            return true;
        if (caller.IsIPv4MappedToIPv6)
            caller = caller.MapToIPv4();
        if (IPAddress.IsLoopback(caller))
            return true;

        return NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(x => x.GetIPProperties().UnicastAddresses)
            .Any(x => x.Address.Equals(caller));
    }
}
