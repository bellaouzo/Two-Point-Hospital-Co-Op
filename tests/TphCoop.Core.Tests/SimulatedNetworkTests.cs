using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

/// <summary>Checks the simulated network itself, because later tests rely on what it promises.</summary>
public class SimulatedNetworkTests
{
    private const int Count = 1000;

    [Theory]
    [InlineData(Channel.Main)]
    [InlineData(Channel.Bulk)]
    public void Reliable_channels_deliver_everything_in_order_on_a_bad_connection(Channel channel)
    {
        Assert.Equal(Enumerable.Range(0, Count), SendNumbers(LinkQuality.Bad, channel, out _));
    }

    [Fact]
    public void Movement_loses_and_skips_messages_but_never_goes_back()
    {
        var received = SendNumbers(LinkQuality.Bad, Channel.Movement, out _);

        Assert.InRange(received.Count, 1, Count - 1);
        Assert.Equal(received.OrderBy(n => n), received);
    }

    [Fact]
    public void Nothing_arrives_before_the_delay()
    {
        SendNumbers(new LinkQuality(Delay: 150), Channel.Main, out var firstArrival);

        Assert.InRange(firstArrival, 150, 166);
    }

    [Fact]
    public void The_same_seed_gives_the_same_result()
    {
        Assert.Equal(
            SendNumbers(LinkQuality.Bad, Channel.Movement, out _), SendNumbers(LinkQuality.Bad, Channel.Movement, out _));
    }

    [Fact]
    public void Disconnecting_tells_both_sides_and_drops_what_is_on_the_way()
    {
        var network = new SimulatedNetwork(LinkQuality.Good);
        int closed = 0, received = 0;
        network.Host.Disconnected += () => closed++;
        network.Client.Disconnected += () => closed++;
        network.Client.Received += (_, _) => received++;
        network.Connect();

        network.Host.Send(Channel.Main, new ArraySegment<byte>(new byte[1]));
        network.Client.Disconnect();
        network.Run(1000);

        Assert.Equal(2, closed);
        Assert.Equal(0, received);
        Assert.Throws<InvalidOperationException>(() => network.Host.Send(Channel.Main, new ArraySegment<byte>(new byte[1])));
    }

    private static List<int> SendNumbers(LinkQuality quality, Channel channel, out int firstArrival)
    {
        var network = new SimulatedNetwork(quality);
        var received = new List<int>();
        var first = -1;
        network.Client.Received += (_, data) =>
        {
            first = first < 0 ? network.Now : first;
            received.Add(BitConverter.ToInt32(data.Array!, data.Offset));
        };
        network.Connect();

        for (var i = 0; i < Count; i++)
        {
            network.Host.Send(channel, new ArraySegment<byte>(BitConverter.GetBytes(i)));
            network.Run(16);
        }

        network.Run(60_000);
        firstArrival = first;
        return received;
    }
}
