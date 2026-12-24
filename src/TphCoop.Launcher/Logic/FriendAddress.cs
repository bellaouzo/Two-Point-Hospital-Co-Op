using System.Globalization;

namespace TphCoop.Launcher.Logic;

/// <summary>An address together with its port, the way one player sends it to the other.</summary>
internal static class FriendAddress
{
    public static string Join(string address, int port) => $"{address}:{port.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Takes "192.168.1.20:28018" apart. False for anything else, such as an address without a port or one with several colons.</summary>
    public static bool TrySplit(string text, out string address, out int port)
    {
        text = text.Trim();
        var colon = text.IndexOf(':');
        address = colon > 0 ? text.Substring(0, colon).Trim() : "";
        port = 0;
        return address.Length > 0 && colon == text.LastIndexOf(':') && CoopSettings.TryReadPort(text.Substring(colon + 1), out port);
    }
}
