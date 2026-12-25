using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Development;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public class SlowTransportTests
{
    [Theory]
    [InlineData(Channel.Main, 200)]
    [InlineData(Channel.Movement, 160)]
    public void Delays_everything_in_order_and_loses_only_movement(Channel channel, int atLeast)
    {
        var now = 0.0;
        var network = new Fake();
        using var slow = new SlowTransport(network, () => now, 0.2, 0.1);
        var arrived = new List<(double Time, byte Number)>();
        slow.Received += (_, data) => arrived.Add((now, data.Array![data.Offset]));
        for (var i = 0; i < 400; i++)
        {
            if (i < 200)
            {
                network.Arrive(channel, (byte)i);
            }

            slow.Poll();
            now += 0.02;
        }

        Assert.InRange(arrived.Count, atLeast, channel == Channel.Main ? 200 : 195);
        Assert.Equal(arrived.Select(a => a.Number).OrderBy(n => n), arrived.Select(a => a.Number));
        Assert.All(arrived, a => Assert.True(a.Time >= (a.Number * 0.02) + 0.1 - 1e-6));
    }

    private sealed class Fake : ITransport
    {
        public event Action? Connected;

        public event Action<DisconnectReason>? Disconnected;

        public event Action<Channel, ArraySegment<byte>>? Received;

        public bool IsConnected => true;

        public string? PeerIdentity => null;

        public void Arrive(Channel channel, byte number) => Received?.Invoke(channel, new ArraySegment<byte>(new[] { number }));

        public void Send(Channel channel, ArraySegment<byte> data) => Connected?.Invoke();

        public void Poll()
        {
        }

        public void Disconnect() => Disconnected?.Invoke(DisconnectReason.Local);

        public void Dispose()
        {
        }
    }
}
