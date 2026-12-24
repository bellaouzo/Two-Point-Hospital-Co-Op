using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TphCoop.Launcher.Logic;

internal static class LocalNetwork
{
    /// <summary>This PC's address on the home network, or null when there is none. The mod's own Host page finds it the same way.</summary>
    public static string? FindAddress()
    {
        try
        {
            // Virtual adapters have addresses too, but normally no way out of the network.
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(network => network.OperationalStatus == OperationalStatus.Up)
                .Select(network => network.GetIPProperties())
                .Where(network => network.GatewayAddresses.Any(gateway => gateway.Address.AddressFamily == AddressFamily.InterNetwork))
                .SelectMany(network => network.UnicastAddresses)
                .FirstOrDefault(address => address.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
        }
        catch (NetworkInformationException)
        {
            return null;
        }
    }
}
