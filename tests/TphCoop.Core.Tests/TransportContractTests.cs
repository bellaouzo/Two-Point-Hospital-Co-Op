using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

/// <summary>What the rest of the mod relies on. Every transport has to pass the same tests.</summary>
public abstract class TransportContractTests : IDisposable
{
    protected abstract ITransport Host { get; }

    [Fact]
    public void Both_sides_learn_that_they_are_connected()
    {
        var connected = 0;
        Host.Connected += () => connected++;
        var client = Join();
        client.Connected += () => connected++;

        PumpUntil(() => connected == 2);

        Assert.True(Host.IsConnected && client.IsConnected);
        Assert.False(string.IsNullOrEmpty(Host.PeerIdentity));
        Assert.False(string.IsNullOrEmpty(client.PeerIdentity));
    }

    [Theory]
    [InlineData(Channel.Main)]
    [InlineData(Channel.Bulk)]
    public void Reliable_messages_arrive_complete_and_in_order_in_both_directions(Channel channel)
    {
        var client = JoinAndConnect();
        List<int> atHost = Numbers(Host, channel), atClient = Numbers(client, channel);

        for (var i = 0; i < 200; i++)
        {
            client.Send(channel, Bytes(i));
            Host.Send(channel, Bytes(i));
        }

        PumpUntil(() => atHost.Count == 200 && atClient.Count == 200);
        Assert.Equal(Enumerable.Range(0, 200), atHost);
        Assert.Equal(Enumerable.Range(0, 200), atClient);
    }

    [Fact]
    public void Movement_arrives_and_never_goes_back()
    {
        var client = JoinAndConnect();
        var received = Numbers(client, Channel.Movement);

        for (var i = 0; i < 200; i++)
        {
            Host.Send(Channel.Movement, Bytes(i));
        }

        PumpUntil(() => received.LastOrDefault() == 199);
        Assert.Equal(received.OrderBy(n => n), received);
    }

    [Theory]
    [InlineData(Channel.Main)]
    [InlineData(Channel.Movement)]
    [InlineData(Channel.Bulk)]
    public void The_largest_message_arrives_and_a_larger_one_is_refused(Channel channel)
    {
        var client = JoinAndConnect();
        var data = new byte[TransportLimits.For(channel)];
        new Random(1).NextBytes(data);
        byte[]? received = null;
        client.Received += (from, part) => received = from == channel ? part.ToArray() : null;

        Host.Send(channel, new ArraySegment<byte>(data));
        PumpUntil(() => received != null);

        Assert.Equal(data, received);
        Assert.Throws<ArgumentException>(() => Host.Send(channel, new ArraySegment<byte>(new byte[data.Length + 1])));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Closing_tells_both_sides_who_did_it(bool hostCloses)
    {
        var client = JoinAndConnect();
        List<DisconnectReason> atHost = Reasons(Host), atClient = Reasons(client);

        (hostCloses ? Host : client).Disconnect();
        PumpUntil(() => atHost.Count > 0 && atClient.Count > 0);

        Assert.Equal(hostCloses ? DisconnectReason.Local : DisconnectReason.Remote, Assert.Single(atHost));
        Assert.Equal(hostCloses ? DisconnectReason.Remote : DisconnectReason.Local, Assert.Single(atClient));
        Assert.Null(Host.PeerIdentity);
        Assert.Throws<InvalidOperationException>(() => Host.Send(Channel.Main, Bytes(1)));
        Assert.Throws<InvalidOperationException>(() => client.Send(Channel.Main, Bytes(1)));
    }

    [Fact]
    public void A_second_client_is_refused_and_the_first_one_plays_on()
    {
        var first = JoinAndConnect();
        var received = Numbers(first, Channel.Main);

        var second = Join();
        var reasons = Reasons(second);
        PumpUntil(() => reasons.Count > 0);
        Host.Send(Channel.Main, Bytes(7));
        PumpUntil(() => received.Count > 0);

        Assert.Equal(DisconnectReason.Full, Assert.Single(reasons));
        Assert.True(first.IsConnected);
    }

    [Fact]
    public void Another_client_can_join_after_the_first_one_left()
    {
        var first = JoinAndConnect();
        first.Disconnect();
        PumpUntil(() => !Host.IsConnected);

        var second = JoinAndConnect();
        var received = Numbers(second, Channel.Main);
        Host.Send(Channel.Main, Bytes(7));

        PumpUntil(() => received.Count > 0);
        Assert.Equal(7, Assert.Single(received));
    }

    public abstract void Dispose();

    protected abstract ITransport Join();

    protected abstract void Pump();

    protected void PumpUntil(Func<bool> done)
    {
        var elapsed = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(10), "It did not happen within 10 seconds.");
            Pump();
        }
    }

    protected static List<DisconnectReason> Reasons(ITransport transport)
    {
        var reasons = new List<DisconnectReason>();
        transport.Disconnected += reasons.Add;
        return reasons;
    }

    private ITransport JoinAndConnect()
    {
        var client = Join();
        PumpUntil(() => client.IsConnected && Host.IsConnected);
        return client;
    }

    private static List<int> Numbers(ITransport transport, Channel channel)
    {
        var numbers = new List<int>();
        transport.Received += (from, data) =>
        {
            Assert.Equal(channel, from);
            numbers.Add(BitConverter.ToInt32(data.Array!, data.Offset));
        };
        return numbers;
    }

    private static ArraySegment<byte> Bytes(int number) => new(BitConverter.GetBytes(number));
}

public sealed class SimulatedTransportTests : TransportContractTests
{
    private readonly SimulatedNetwork _network = new(LinkQuality.Good);

    protected override ITransport Host => _network.Host;

    public override void Dispose()
    {
    }

    protected override ITransport Join() => _network.Join();

    protected override void Pump() => _network.Run(16);
}

public sealed class DirectIpTransportTests : TransportContractTests
{
    private readonly DirectIpTransport _host = DirectIpTransport.Host(0, thisPcOnly: true);
    private readonly List<ITransport> _clients = new();

    protected override ITransport Host => _host;

    [Fact]
    public void A_used_port_is_reported()
    {
        Assert.Throws<IOException>(() => DirectIpTransport.Host(_host.Port, thisPcOnly: true));
    }

    [Fact]
    public void Names_are_looked_up()
    {
        var client = Join("localhost", _host.Port);
        PumpUntil(() => client.IsConnected);
    }

    [Fact]
    public void An_unknown_name_counts_as_unreachable()
    {
        // ".invalid" is reserved, so it can never exist.
        var reasons = Reasons(Join("tphcoop.invalid", 1));
        PumpUntil(() => reasons.Count > 0);
        Assert.Equal(DisconnectReason.Unreachable, Assert.Single(reasons));
    }

    public override void Dispose()
    {
        _clients.ForEach(client => client.Dispose());
        _host.Dispose();
    }

    protected override ITransport Join() => Join("127.0.0.1", _host.Port);

    protected override void Pump()
    {
        _host.Poll();
        _clients.ForEach(client => client.Poll());
        Thread.Sleep(1);
    }

    private ITransport Join(string address, int port)
    {
        var client = DirectIpTransport.Join(address, port);
        _clients.Add(client);
        return client;
    }
}

/// <summary>In a class of its own, because it waits 5 seconds and can do that while the others run.</summary>
public sealed class DirectIpTimeoutTests
{
    [Fact]
    public void An_address_without_a_host_counts_as_unreachable()
    {
        int port;
        using (var free = DirectIpTransport.Host(0, thisPcOnly: true))
        {
            port = free.Port;
        }

        using var client = DirectIpTransport.Join("127.0.0.1", port);
        DisconnectReason? reason = null;
        client.Disconnected += r => reason = r;
        for (var elapsed = Stopwatch.StartNew(); reason == null && elapsed.Elapsed < TimeSpan.FromSeconds(10); Thread.Sleep(5))
        {
            client.Poll();
        }

        Assert.Equal(DisconnectReason.Unreachable, reason);
    }
}
