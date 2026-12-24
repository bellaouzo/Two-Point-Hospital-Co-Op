using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TphCoop.Plugin.Menu;

internal static class LocalNetwork
{
    /// <summary>
    /// This PC's address on the home network, or null when there is none. Only to show on screen, never for the log.
    /// </summary>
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
