using System;
using System.Collections.Generic;
using TphCoop.Core.Messages;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public sealed class TrafficReportTests
{
    private readonly SimulatedNetwork _network = new(new LinkQuality());
    private readonly List<string> _lines = new();
    private readonly TrafficReport _host;

    public TrafficReportTests() => _host = new TrafficReport(_network.Host, () => _network.Now / 1000.0, _lines.Add);

    [Fact]
    public void Everything_still_arrives()
    {
        var received = new List<byte>();
        _host.Received += (_, data) => received.Add(data.Array![data.Offset]);
        _network.Connect();
        _network.Client.Send(Channel.Main, new ArraySegment<byte>(new byte[] { MessageTypes.Ready.Id }));
        Run(100);

        Assert.True(_host.IsConnected);
        Assert.Equal(MessageTypes.Ready.Id, Assert.Single(received));
    }

    [Fact]
    public void Names_each_message_but_only_counts_the_ones_that_come_in_masses()
    {
        _network.Connect();
        _host.Send(Channel.Main, new ArraySegment<byte>(new byte[] { MessageTypes.Accept.Id, 1, 2 }));
        _host.Send(Channel.Main, new ArraySegment<byte>(new byte[] { 255 }));
        _host.Send(Channel.Bulk, new ArraySegment<byte>(new byte[] { MessageTypes.SnapshotChunk.Id, 1 }));
        _host.Send(Channel.Movement, new ArraySegment<byte>(new byte[] { MessageTypes.Ping.Id }));

        Assert.Contains("Sent Accept, 3 bytes", _lines);
        Assert.Contains("Sent unknown message 255, 1 bytes", _lines);
        Assert.DoesNotContain(_lines, line => line.Contains("Ping") || line.Contains("Chunk"));

        Run(10_100);
        Assert.Contains("Last 10 seconds: sent Main 2 (4 bytes), Movement 1 (1 bytes), Bulk 1 (2 bytes). Received nothing", _lines);
    }

    [Fact]
    public void Says_why_a_connection_ended()
    {
        _network.Connect();
        _network.Break();

        Assert.Equal("Connection closed: TimedOut", _lines[_lines.Count - 1]);
    }

    private void Run(int milliseconds)
    {
        for (var i = 0; i < milliseconds; i += 20)
        {
            _network.Run(20);
            _host.Poll();
        }
    }
}
