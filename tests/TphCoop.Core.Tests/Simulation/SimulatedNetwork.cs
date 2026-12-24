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
/// Two connected transports in memory. Delay, loss and reordering come from a fixed seed and a clock that only moves
/// when told to, so a failing test fails the same way every time.
/// </summary>
internal sealed class SimulatedNetwork
{
    private readonly Random _random;
    private readonly LinkQuality _quality;
    private readonly End _host;
    private readonly End _client;

    public SimulatedNetwork(LinkQuality quality, int seed = 1)
    {
        _quality = quality;
        _random = new Random(seed);
        _host = new End(this);
        _client = new End(this) { Other = _host };
        _host.Other = _client;
    }

    public ITransport Host => _host;

    public ITransport Client => _client;

    public int Now { get; private set; }

    public void Connect()
    {
        _host.Open();
        _client.Open();
    }

    /// <summary>Moves time forward in steps of one frame, and lets both sides receive.</summary>
    public void Run(int milliseconds)
    {
        for (var end = Now + milliseconds; Now < end;)
        {
            Now = Math.Min(end, Now + 16);
            Host.Poll();
            Client.Poll();
        }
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

        public event Action? Disconnected;

        public event Action<Channel, ArraySegment<byte>>? Received;

        public End? Other { get; set; }

        public bool IsConnected { get; private set; }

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
            Close();
            Other!.Close();
        }

        public void Dispose() => Disconnect();

        private void Close()
        {
            if (!IsConnected)
            {
                return;
            }

            IsConnected = false;
            _incoming.Clear();
            Disconnected?.Invoke();
        }
    }

    private sealed record Packet(Channel Channel, int Number, int Arrival, byte[] Data);
}
