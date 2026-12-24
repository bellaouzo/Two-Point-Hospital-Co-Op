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

/// <summary>Moves messages between the two players. Everything happens inside <see cref="Poll"/>, on the calling thread.</summary>
public interface ITransport : IDisposable
{
    event Action? Connected;

    event Action? Disconnected;

    /// <summary>The data is only valid during the call, because the buffer is used again afterwards.</summary>
    event Action<Channel, ArraySegment<byte>>? Received;

    bool IsConnected { get; }

    void Send(Channel channel, ArraySegment<byte> data);

    void Poll();

    void Disconnect();
}
