using System;

namespace TphCoop.Core.Transport;

public enum Channel : byte
{
    /// <summary>Everything arrives, in order.</summary>
    Main = 0,

    /// <summary>Only the newest message matters. Messages may be lost, and older ones are dropped.</summary>
    Movement = 1,

    /// <summary>Like Main, but separate, so that a large transfer does not hold up play.</summary>
    Bulk = 2,
}

public enum DisconnectReason
{
    /// <summary>This side closed the connection.</summary>
    Local,

    /// <summary>The other side closed the connection.</summary>
    Remote,

    /// <summary>The other side stopped answering.</summary>
    TimedOut,

    /// <summary>Nobody answered at that address.</summary>
    Unreachable,

    /// <summary>The host already has another player.</summary>
    Full,

    /// <summary>Something answered, but it did not accept the connection.</summary>
    Refused,
}

/// <summary>
/// What every transport accepts. Steam allows 1,200 bytes for unreliable messages and 1 MB for reliable ones, and the
/// direct IP library 1,020 bytes for unreliable ones.
/// </summary>
public static class TransportLimits
{
    public const int MaxMovementSize = 1000;
    public const int MaxReliableSize = 64 * 1024;

    public static int For(Channel channel) => channel == Channel.Movement ? MaxMovementSize : MaxReliableSize;
}

/// <summary>
/// Moves messages between the two players. Everything happens inside <see cref="Poll"/>, on the calling thread.
/// A joining transport starts to connect when it is created, and is finished after <see cref="Disconnected"/>.
/// A hosting one goes on waiting for the next player, and refuses a second one with <see cref="DisconnectReason.Full"/>.
/// </summary>
public interface ITransport : IDisposable
{
    event Action? Connected;

    /// <summary>Also raised when a connection could not be made.</summary>
    event Action<DisconnectReason>? Disconnected;

    /// <summary>The data is only valid during the call, because the buffer is used again afterwards.</summary>
    event Action<Channel, ArraySegment<byte>>? Received;

    bool IsConnected { get; }

    /// <summary>
    /// Who is on the other side: a Steam account or an address. Null when not connected. This is private, so it must
    /// not be written to the log.
    /// </summary>
    string? PeerIdentity { get; }

    /// <exception cref="InvalidOperationException">Not connected.</exception>
    /// <exception cref="ArgumentException">Larger than <see cref="TransportLimits"/> allows for the channel.</exception>
    void Send(Channel channel, ArraySegment<byte> data);

    void Poll();

    /// <summary>Closes the connection at once. Messages that are still on the way may be lost.</summary>
    void Disconnect();
}
