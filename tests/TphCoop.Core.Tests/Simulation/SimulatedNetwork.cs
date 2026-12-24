using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Tests.Simulation;

/// <summary>How bad the connection is. Times are in milliseconds.</summary>
internal sealed record LinkQuality(int Delay = 0, int Jitter = 0, double Loss = 0)
{
    public static readonly LinkQuality Good = new(50, 5);
    public static readonly LinkQuality Normal = new(150, 30, 0.01);
    public static readonly LinkQuality Bad = new(300, 120, 0.05);
}

/// <summary>
/// Transports in memory: one host, and clients that join it. Delay, loss and reordering come from a fixed seed and a clock that only moves
/// when told to, so a failing test fails the same way every time.
/// </summary>
internal sealed class SimulatedNetwork
{
    private readonly Random _random;
    private readonly LinkQuality _quality;
    private readonly End _host;
    private readonly End _client;
    private readonly List<End> _all = new();

    public SimulatedNetwork(LinkQuality quality, int seed = 1)
    {
        _quality = quality;
        _random = new Random(seed);
        _host = Add();
        _client = Add();
    }

    public ITransport Host => _host;

    public ITransport Client => _client;

    public int Now { get; private set; }

    public void Connect() => Connect(_client);

    /// <summary>Another player who tries to join. The result shows when time moves on.</summary>
    public ITransport Join()
    {
        var client = Add();
        client.WantsToJoin = true;
        return client;
    }

    /// <summary>The cable is pulled. Both sides notice it by themselves.</summary>
    public void Break()
    {
        _host.Close(DisconnectReason.TimedOut);
        _all.ForEach(end => end.Close(DisconnectReason.TimedOut));
    }

    /// <summary>Moves time forward in steps of one frame, and lets both sides receive.</summary>
    public void Run(int milliseconds)
    {
        for (var end = Now + milliseconds; Now < end;)
        {
            Now = Math.Min(end, Now + 16);
            _all.ToList().ForEach(end => end.Poll());
        }
    }

    private End Add()
    {
        var end = new End(this);
        _all.Add(end);
        return end;
    }

    private void Connect(End client)
    {
        if (_host.IsConnected)
        {
            client.Refuse();
            return;
        }

        client.Other = _host;
        _host.Other = client;
        _host.Open();
        client.Open();
    }

    private sealed class End : ITransport
    {
        private readonly SimulatedNetwork _network;
        private readonly List<Packet> _incoming = new();
        private readonly int[] _nextNumber = new int[3];
        private readonly int[] _lastArrival = new int[3];
        private int _newestMovement = -1;

        public End(SimulatedNetwork network) => _network = network;

        public event Action? Connected;

        public event Action<DisconnectReason>? Disconnected;

        public event Action<Channel, ArraySegment<byte>>? Received;

        public End? Other { get; set; }

        public bool WantsToJoin { get; set; }

        public bool IsConnected { get; private set; }

        public string? PeerIdentity => IsConnected ? "simulated" : null;

        public void Refuse() => Disconnected?.Invoke(DisconnectReason.Full);

        public void Open()
        {
            IsConnected = true;
            Connected?.Invoke();
        }

        public void Send(Channel channel, ArraySegment<byte> data)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Not connected.");
            }

            if (data.Count > TransportLimits.For(channel))
            {
                throw new ArgumentException("Too large.", nameof(data));
            }

            var quality = _network._quality;
            var number = _nextNumber[(int)channel]++;
            var arrival = _network.Now + quality.Delay + _network._random.Next(quality.Jitter + 1);
            while (_network._random.NextDouble() < quality.Loss)
            {
                if (channel == Channel.Movement)
                {
                    return;
                }

                // A lost message is noticed and sent again, which takes a round trip.
                arrival += quality.Delay * 2 + 1;
            }

            if (channel != Channel.Movement)
            {
                // In order: nothing arrives before what was sent earlier.
                arrival = _lastArrival[(int)channel] = Math.Max(arrival, _lastArrival[(int)channel]);
            }

            Other!._incoming.Add(new Packet(channel, number, arrival, data.ToArray()));
        }

        public void Poll()
        {
            if (WantsToJoin)
            {
                WantsToJoin = false;
                _network.Connect(this);
            }

            var due = _incoming.Where(p => p.Arrival <= _network.Now)
                .OrderBy(p => p.Arrival).ThenBy(p => p.Channel).ThenBy(p => p.Number).ToList();
            foreach (var packet in due)
            {
                _incoming.Remove(packet);
                if (!IsConnected)
                {
                    continue;
                }

                if (packet.Channel == Channel.Movement)
                {
                    if (packet.Number < _newestMovement)
                    {
                        continue;
                    }

                    _newestMovement = packet.Number;
                }

                Received?.Invoke(packet.Channel, new ArraySegment<byte>(packet.Data));
            }
        }

        public void Disconnect()
        {
            Close(DisconnectReason.Local);
            Other?.Close(DisconnectReason.Remote);
        }

        public void Dispose() => Disconnect();

        public void Close(DisconnectReason reason)
        {
            if (!IsConnected)
            {
                return;
            }

            IsConnected = false;
            _incoming.Clear();
            Array.Clear(_nextNumber, 0, 3);
            Array.Clear(_lastArrival, 0, 3);
            _newestMovement = -1;
            Disconnected?.Invoke(reason);
        }
    }

    private sealed record Packet(Channel Channel, int Number, int Arrival, byte[] Data);
}
