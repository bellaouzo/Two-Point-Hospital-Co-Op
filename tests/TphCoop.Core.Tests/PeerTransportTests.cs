using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public sealed class PeerTransportTests : TransportContractTests
{
    private const ulong HostId = 100;

    private readonly PeerHub _hub = new();
    private readonly List<PeerTransport> _all = new();
    private readonly HashSet<ulong> _lobby = new() { 101, 102, 103 };
    private readonly PeerTransport _host;
    private ulong _nextId = 101;

    public PeerTransportTests() => _host = Add(PeerTransport.Host(_hub.Add(HostId), Clock, _lobby.Contains));

    protected override ITransport Host => _host;

    [Fact]
    public void Someone_who_is_not_in_the_lobby_gets_no_answer()
    {
        _lobby.Clear();
        var client = Join();
        var reasons = Reasons(client);
        Pass(25);

        Assert.False(_host.IsConnected);
        Assert.Equal(DisconnectReason.Unreachable, Assert.Single(reasons));
    }

    [Fact]
    public void Someone_whom_the_lobby_shows_a_little_later_still_gets_in()
    {
        var members = _lobby.ToArray();
        _lobby.Clear();
        var client = Join();
        Pass(2);
        Assert.False(client.IsConnected);

        foreach (var member in members)
        {
            _lobby.Add(member);
        }

        Pass(1);
        Assert.True(client.IsConnected);
        Assert.True(_host.IsConnected);
    }

    [Fact]
    public void Silence_ends_the_connection_on_both_sides()
    {
        var client = Joined();
        List<DisconnectReason> atHost = Reasons(_host), atClient = Reasons(client);
        _hub.IsCut = true;
        Pass(15);
        Assert.Empty(atHost.Concat(atClient));

        Pass(10);
        Assert.Equal(DisconnectReason.TimedOut, Assert.Single(atHost));
        Assert.Equal(DisconnectReason.TimedOut, Assert.Single(atClient));
    }

    [Fact]
    public void Nothing_ends_while_both_only_wait()
    {
        var client = Joined();
        Pass(300);
        Assert.True(_host.IsConnected && client.IsConnected);
    }

    [Fact]
    public void A_side_that_loads_for_long_does_not_think_that_the_other_one_is_gone()
    {
        var client = Joined();
        _hub.Now += 60;
        client.Poll();
        Assert.True(client.IsConnected);
    }

    [Fact]
    public void A_player_who_crashed_can_come_back_at_once()
    {
        Joined();
        var reasons = Reasons(_host);

        // The same account starts again without a goodbye.
        var again = Add(PeerTransport.Join(_hub.Add(101), Clock, HostId));
        PumpUntil(() => again.IsConnected);

        Assert.Equal(DisconnectReason.TimedOut, Assert.Single(reasons));
        Assert.True(_host.IsConnected);
    }

    [Fact]
    public void Packets_of_an_earlier_connection_are_ignored()
    {
        var client = Joined();
        var stranger = _hub.Add(103);
        var received = 0;
        _host.Received += (_, _) => received++;

        foreach (var channel in new[] { Channel.Main, Channel.Movement, Channel.Bulk })
        {
            stranger.Send(HostId, channel, new byte[] { 1, 2, 3, 4, 0, 1, 0, 0, 0, 9, 9 }, 11);
            stranger.Send(HostId, channel, new byte[] { 1 }, 1);
        }

        Pass(1);
        Assert.Equal(0, received);
        Assert.True(client.IsConnected);
    }

    [Fact]
    public void A_failure_that_the_network_reports_ends_the_connection()
    {
        var client = Joined();
        var reasons = Reasons(client);
        _hub.Fail(101, HostId);
        Assert.Equal(DisconnectReason.TimedOut, Assert.Single(reasons));
    }

    [Fact]
    public void A_whole_session_with_a_snapshot_works()
    {
        var host = CoopSession.Host(_host, Self());
        var client = CoopSession.Join(Join(), Self());
        var sender = new SnapshotSender(host);
        var receiver = new SnapshotReceiver(client);
        var level = Enumerable.Range(0, 900_000).Select(n => (byte)(n * 7)).ToArray();
        Snapshot? arrived = null;
        SessionEnd? end = null;
        host.Ended += e => end = e;

        void Step()
        {
            _hub.Now += 0.016;
            sender.Update(_hub.Now);
            host.Update(_hub.Now);
            client.Update(_hub.Now);
        }

        for (var i = 0; i < 2000 && arrived == null; i++)
        {
            Step();
            if (host.State == SessionState.Joined && sender.State == VisitState.Outside)
            {
                sender.Send(new Snapshot("901", new byte[] { 1 }, level));
            }

            arrived = receiver.Take();
        }

        Assert.Equal(level, arrived!.Level);
        client.Leave();
        for (var i = 0; i < 300 && end == null; i++)
        {
            Step();
        }

        Assert.Equal(EndReason.OtherLeft, end!.Reason);
        Assert.Equal(SessionState.Waiting, host.State);
    }

    public override void Dispose() => _all.ForEach(transport => transport.Dispose());

    protected override ITransport Join() => Add(PeerTransport.Join(_hub.Add(_nextId++), Clock, HostId));

    protected override void Pump()
    {
        _hub.Now += 0.016;
        _all.ToList().ForEach(transport => transport.Poll());
    }

    private static PlayerIdentity Self() => new("0.1.0", "1.29.52", new byte[Hello.HashSize], new byte[Hello.HashSize], "Player");

    private PeerTransport Joined()
    {
        var client = (PeerTransport)Join();
        PumpUntil(() => client.IsConnected && _host.IsConnected);
        return client;
    }

    private void Pass(double seconds)
    {
        for (var end = _hub.Now + seconds; _hub.Now < end;)
        {
            Pump();
        }
    }

    private double Clock() => _hub.Now;

    private PeerTransport Add(PeerTransport transport)
    {
        _all.Add(transport);
        return transport;
    }
}
