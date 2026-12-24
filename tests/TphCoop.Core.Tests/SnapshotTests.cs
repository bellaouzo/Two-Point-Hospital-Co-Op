using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public class SnapshotTests
{
    private readonly SimulatedNetwork _network = new(LinkQuality.Bad);
    private readonly List<SessionEnd> _hostEnds = new();
    private readonly List<SessionEnd> _clientEnds = new();
    private readonly CoopSession _host;
    private readonly CoopSession _client;
    private readonly SnapshotSender _sender;
    private readonly SnapshotReceiver _receiver;

    public SnapshotTests()
    {
        _host = CoopSession.Host(_network.Host, Self());
        _client = CoopSession.Join(_network.Client, Self());
        _host.Ended += _hostEnds.Add;
        _client.Ended += _clientEnds.Add;
        _sender = new SnapshotSender(_host);
        _receiver = new SnapshotReceiver(_client);
        _network.Connect();
        Run(10);
        Assert.Equal(SessionState.Joined, _client.State);
    }

    [Fact]
    public void A_large_hospital_arrives_complete_over_a_bad_connection()
    {
        var snapshot = Create(8_000_000);
        _sender.Send(snapshot);
        Assert.Equal(VisitState.Sending, _sender.State);

        Run(120, () => _sender.State != VisitState.Sending);
        Assert.Equal(VisitState.Opening, _sender.State);
        Same(snapshot, _receiver.Take());
        Assert.Null(_receiver.Take());

        _receiver.Ready();
        Run(5);
        Assert.Equal(VisitState.Inside, _sender.State);
        Assert.Empty(_hostEnds.Concat(_clientEnds));
    }

    [Fact]
    public void Both_sides_see_the_progress()
    {
        _sender.Send(Create(3_000_000));
        var before = 0f;
        for (var i = 0; i < 3; i++)
        {
            Run(2);
            Assert.InRange(_sender.Progress, before, _receiver.Progress);
            Assert.True(_sender.Progress > before);
            before = _sender.Progress;
        }
    }

    [Fact]
    public void Play_goes_on_during_a_transfer()
    {
        _sender.Send(Create(8_000_000));
        Run(10);
        Assert.Equal(VisitState.Sending, _sender.State);
        Assert.InRange(_client.RoundTrip!.Value, 600, 900);
    }

    [Fact]
    public void Closing_the_hospital_cancels_the_transfer_and_the_next_one_works()
    {
        _sender.Send(Create(3_000_000));
        Run(3);
        _sender.Tell(HospitalState.Closed);
        Run(10);
        Assert.Equal(HospitalState.Closed, _receiver.Host);
        Assert.Null(_receiver.Take());
        Assert.Equal(VisitState.Outside, _sender.State);

        var second = Create(200_000, seed: 2);
        _sender.Send(second);
        Run(10);
        Same(second, _receiver.Take());
        Assert.Empty(_hostEnds.Concat(_clientEnds));
    }

    [Fact]
    public void A_newer_snapshot_replaces_an_older_one()
    {
        _sender.Send(Create(3_000_000));
        Run(2);
        var second = Create(200_000, seed: 2);
        _sender.Send(second);
        Run(15);

        Same(second, _receiver.Take());
        Assert.Empty(_hostEnds.Concat(_clientEnds));
    }

    [Fact]
    public void The_client_learns_that_the_host_is_busy()
    {
        Assert.Equal(HospitalState.Closed, _receiver.Host);
        _sender.Tell(HospitalState.Busy);
        Run(3);
        Assert.Equal(HospitalState.Busy, _receiver.Host);
        _sender.Send(Create(1000));
        Run(3);
        Assert.Null(_receiver.Host);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leaving_midway_leaves_the_host_ready_for_the_next_player(bool byBreaking)
    {
        _sender.Send(Create(3_000_000));
        Run(3);
        if (byBreaking)
        {
            _network.Break();
        }
        else
        {
            _client.Leave();
        }

        Run(5);
        Assert.Equal(VisitState.Outside, _sender.State);
        Assert.Equal(SessionState.Waiting, _host.State);
        Assert.Equal(SessionState.Closed, _client.State);
        Assert.Single(_hostEnds);
        Assert.Single(_clientEnds);
    }

    [Fact]
    public void A_client_that_never_opens_the_hospital_does_not_hold_up_the_host()
    {
        _sender.Send(Create(1000));
        Run(130);
        Assert.Equal(EndReason.JoinStopped, Assert.Single(_hostEnds).Reason);
        Assert.Equal(EndReason.JoinStopped, Assert.Single(_clientEnds).Reason);
        Assert.Equal(SessionState.Waiting, _host.State);
    }

    [Fact]
    public void A_damaged_snapshot_is_refused()
    {
        _host.Link.Send(MessageTypes.SnapshotBegin, new SnapshotBegin(1, "901", 1, 1, new byte[SnapshotBegin.HashSize]));
        _host.Link.Send(MessageTypes.SnapshotChunk, new SnapshotChunk(new ArraySegment<byte>(new byte[2])));
        Run(5);
        Assert.Equal(EndReason.BadData, Assert.Single(_clientEnds).Reason);
        Assert.Null(_receiver.Take());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_piece_that_does_not_fit_is_refused(int size)
    {
        _host.Link.Send(MessageTypes.SnapshotBegin, new SnapshotBegin(1, "901", 1, 1, new byte[SnapshotBegin.HashSize]));
        _host.Link.Send(MessageTypes.SnapshotChunk, new SnapshotChunk(new ArraySegment<byte>(new byte[size])));
        Run(5);
        Assert.Equal(EndReason.BadData, Assert.Single(_clientEnds).Reason);
    }

    [Fact]
    public void A_piece_without_a_beginning_is_refused()
    {
        _host.Link.Send(MessageTypes.SnapshotChunk, new SnapshotChunk(new ArraySegment<byte>(new byte[1])));
        Run(5);
        Assert.Equal(EndReason.BadData, Assert.Single(_clientEnds).Reason);
    }

    [Fact]
    public void A_client_cannot_be_ready_early()
    {
        _sender.Send(Create(3_000_000));
        Run(1);
        _client.Link.Send(MessageTypes.Ready, new Ready(1));
        Run(5);
        Assert.Equal(EndReason.BadData, Assert.Single(_hostEnds).Reason);
    }

    [Fact]
    public void Arrives_over_a_real_connection_that_loses_every_twentieth_packet()
    {
        using var transport = DirectIpTransport.Host(0, thisPcOnly: true);
        using var relay = new LossyRelay(transport.Port, 0.05);
        using var host = CoopSession.Host(transport, Self());
        using var client = CoopSession.Join(DirectIpTransport.Join("127.0.0.1", relay.Port), Self());
        var sender = new SnapshotSender(host);
        var receiver = new SnapshotReceiver(client);
        var snapshot = Create(2_000_000);
        Snapshot? arrived = null;

        var time = Stopwatch.StartNew();
        while (arrived == null)
        {
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(40), $"Only {receiver.Progress:P0} arrived in time.");
            if (host.State == SessionState.Joined && sender.State == VisitState.Outside)
            {
                sender.Send(snapshot);
            }

            sender.Update(time.Elapsed.TotalSeconds);
            host.Update(time.Elapsed.TotalSeconds);
            client.Update(time.Elapsed.TotalSeconds);
            arrived = receiver.Take();
            Thread.Sleep(1);
        }

        Same(snapshot, arrived);
        Assert.True(relay.Lost > 20, $"Only {relay.Lost} packets were lost.");
    }

    [Fact]
    public void Both_sides_notice_when_the_network_is_unplugged()
    {
        using var transport = DirectIpTransport.Host(0, thisPcOnly: true);
        using var relay = new LossyRelay(transport.Port, 0);
        using var host = CoopSession.Host(transport, Self());
        using var client = CoopSession.Join(DirectIpTransport.Join("127.0.0.1", relay.Port), Self());
        var ends = new List<SessionEnd>();
        host.Ended += ends.Add;
        client.Ended += ends.Add;

        var time = Stopwatch.StartNew();
        var unplugged = false;
        while (ends.Count < 2)
        {
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(20), "It was not noticed in time.");
            host.Update(time.Elapsed.TotalSeconds);
            client.Update(time.Elapsed.TotalSeconds);
            if (!unplugged && client.State == SessionState.Joined && host.State == SessionState.Joined)
            {
                unplugged = true;
                relay.Unplug();
            }

            Thread.Sleep(1);
        }

        Assert.All(ends, end => Assert.Equal(EndReason.Lost, end.Reason));
        Assert.Equal(SessionState.Waiting, host.State);
        Assert.Equal(SessionState.Closed, client.State);
    }

    private static Snapshot Create(int size, int seed = 1)
    {
        var random = new Random(seed);
        var career = new byte[size / 20];
        var level = new byte[size];
        random.NextBytes(career);
        random.NextBytes(level);
        return new Snapshot("901", career, level);
    }

    private static void Same(Snapshot expected, Snapshot? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.LevelId, actual!.LevelId);
        Assert.True(expected.Career.SequenceEqual(actual.Career));
        Assert.True(expected.Level.SequenceEqual(actual.Level));
    }

    private static PlayerIdentity Self() => new("0.1.0", "1.29.52", new byte[Hello.HashSize], new byte[Hello.HashSize], "Player");

    private void Run(int seconds, Func<bool>? until = null)
    {
        for (var end = _network.Now + seconds * 1000; _network.Now < end && until?.Invoke() != true;)
        {
            var now = _network.Now / 1000.0;
            _sender.Update(now);
            _host.Update(now);
            _client.Update(now);
            _network.Run(16);
        }
    }

    /// <summary>Passes packets between two programs on this PC and drops some of them.</summary>
    private sealed class LossyRelay : IDisposable
    {
        private readonly UdpClient _outside = new(new IPEndPoint(IPAddress.Loopback, 0));
        private readonly UdpClient _inside = new(new IPEndPoint(IPAddress.Loopback, 0));
        private readonly IPEndPoint _host;
        private double _loss;
        private readonly Random _random = new(1);
        private IPEndPoint? _client;
        private int _lost;

        public LossyRelay(int hostPort, double loss)
        {
            _host = new IPEndPoint(IPAddress.Loopback, hostPort);
            _loss = loss;
            Start(_outside, from => _client = from, () => (_inside, _host));
            Start(_inside, _ => { }, () => (_outside, _client));
        }

        public int Port => ((IPEndPoint)_outside.Client.LocalEndPoint).Port;

        public int Lost => _lost;

        public void Unplug() => _loss = 1;

        public void Dispose()
        {
            _outside.Dispose();
            _inside.Dispose();
        }

        private void Start(UdpClient socket, Action<IPEndPoint> seen, Func<(UdpClient Socket, IPEndPoint? Address)> target)
        {
            var thread = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        IPEndPoint? from = null;
                        var data = socket.Receive(ref from);
                        seen(from!);
                        bool drop;
                        lock (_random)
                        {
                            drop = _random.NextDouble() < _loss;
                        }

                        if (drop)
                        {
                            Interlocked.Increment(ref _lost);
                        }
                        else if (target() is { Address: { } address } next)
                        {
                            next.Socket.Send(data, data.Length, address);
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        return;
                    }
                    catch (SocketException)
                    {
                        // The other end has closed, or this one is about to.
                        if (socket.Client == null)
                        {
                            return;
                        }
                    }
                }
            })
            { IsBackground = true };
            thread.Start();
        }
    }
}
