using TphCoop.Core.Transport;

namespace TphCoop.SteamTest;

/// <summary>Steam, or the dry run that stands in for it.</summary>
internal interface ILink
{
    /// <summary>What the mod uses.</summary>
    IPeerNetwork OpenNetwork();

    /// <summary>Single packets next to the mod's own channels, to find the limits. Returns false when Steam refuses the size.</summary>
    bool Send(ulong peer, byte[] data, bool isReliable);

    byte[]? Receive();

    /// <summary>For example "direct" or "through a Steam relay".</summary>
    string DescribeWay(ulong peer);
}
