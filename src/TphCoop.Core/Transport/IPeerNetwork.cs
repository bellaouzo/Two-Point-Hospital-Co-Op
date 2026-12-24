using System;

namespace TphCoop.Core.Transport;

/// <summary>
/// Packets to and from players that are known by a number, such as a Steam account. There are no connections: whoever knows
/// the number can send. <see cref="PeerTransport"/> adds the rest.
/// </summary>
public interface IPeerNetwork : IDisposable
{
    /// <summary>
    /// Someone sends something for the first time. Their packets arrive only after <see cref="Accept"/>.
    /// </summary>
    event Action<ulong>? Requested;

    /// <summary>Packets do not get through to this player.</summary>
    event Action<ulong>? Failed;

    void Accept(ulong peer);

    /// <summary>Stops the traffic with this player, but only after what was sent has had time to arrive.</summary>
    void Close(ulong peer);

    /// <returns>False when the packet cannot be sent at all.</returns>
    bool Send(ulong peer, Channel channel, byte[] data, int size);

    /// <summary>Returns the next packet, or false when there is none. The buffer is made larger when that is needed.</summary>
    bool TryReceive(Channel channel, ref byte[] buffer, out int size, out ulong peer);
}
