using System;
using System.Collections.Generic;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Development;

/// <summary>
/// For tests on one PC: what arrives waits, as if it had come a long way. Both copies need one, because each only holds up
/// what it receives.
/// </summary>
public sealed class SlowTransport : ITransport
{
    private readonly ITransport _transport;
    private readonly Func<double> _clock;
    private readonly double _way;
    private readonly double _loss;
    private readonly Random _random = new(1);
    private readonly Queue<(double Due, Channel Channel, byte[] Data)>[] _waiting = { new(), new(), new() };

    /// <param name="transport">Belongs to this one from now on.</param>
    /// <param name="clock">Seconds on a clock that never goes back.</param>
    /// <param name="roundTrip">Seconds for the way there and back.</param>
    /// <param name="loss">How many of the packets get lost, from 0 to 1.</param>
    public SlowTransport(ITransport transport, Func<double> clock, double roundTrip, double loss)
    {
        _transport = transport;
        _clock = clock;
        _way = roundTrip / 2;
        _loss = loss;
        transport.Connected += () => Connected?.Invoke();
        transport.Disconnected += OnDisconnected;
        transport.Received += OnReceived;
    }

    public event Action? Connected;

    public event Action<DisconnectReason>? Disconnected;

    public event Action<Channel, ArraySegment<byte>>? Received;

    public bool IsConnected => _transport.IsConnected;

    public string? PeerIdentity => _transport.PeerIdentity;

    /// <summary>The connections that docs/TESTING.md asks for, or null for one without any delay.</summary>
    public static (double RoundTrip, double Loss)? Find(string profile) => profile switch
    {
        "good" => (0.05, 0),
        "normal" => (0.15, 0.01),
        "bad" => (0.3, 0.05),
        _ => null,
    };

    public void Send(Channel channel, ArraySegment<byte> data) => _transport.Send(channel, data);

    public void Poll()
    {
        _transport.Poll();
        foreach (var waiting in _waiting)
        {
            while (IsConnected && waiting.Count > 0 && waiting.Peek().Due <= _clock())
            {
                var (_, channel, data) = waiting.Dequeue();
                Received?.Invoke(channel, new ArraySegment<byte>(data));
            }
        }
    }

    public void Disconnect() => _transport.Disconnect();

    public void Dispose() => _transport.Dispose();

    private void OnDisconnected(DisconnectReason reason)
    {
        foreach (var waiting in _waiting)
        {
            waiting.Clear();
        }

        Disconnected?.Invoke(reason);
    }

    private void OnReceived(Channel channel, ArraySegment<byte> data)
    {
        var due = _clock() + (_way * (1 + (_random.NextDouble() * 0.4)));
        while (_random.NextDouble() < _loss)
        {
            if (channel == Channel.Movement)
            {
                return;
            }

            // The other channels send it again, and everything after it has to wait.
            due += _way * 3;
        }

        var copy = new byte[data.Count];
        Buffer.BlockCopy(data.Array!, data.Offset, copy, 0, data.Count);
        _waiting[(int)channel].Enqueue((due, channel, copy));
    }
}
