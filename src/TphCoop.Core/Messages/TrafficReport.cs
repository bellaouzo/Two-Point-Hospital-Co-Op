using System;
using System.Linq;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Messages;

/// <summary>
/// Passes everything on to another transport and writes down what goes through it, for the detailed log. Says nothing about
/// what is in a message, or who is on the other side.
/// </summary>
public sealed class TrafficReport : ITransport
{
    private const double SummaryInterval = 10;

    private static readonly string?[] s_names = MakeNames();

    private readonly ITransport _transport;
    private readonly Func<double> _clock;
    private readonly Action<string> _write;
    private readonly Count[] _sent = new Count[3];
    private readonly Count[] _received = new Count[3];
    private double _nextSummary;

    /// <param name="transport">Belongs to the report from now on.</param>
    /// <param name="clock">Seconds on a clock that never goes back.</param>
    /// <param name="write">Gets one line of text at a time.</param>
    public TrafficReport(ITransport transport, Func<double> clock, Action<string> write)
    {
        _transport = transport;
        _clock = clock;
        _write = write;
        transport.Connected += OnConnected;
        transport.Disconnected += OnDisconnected;
        transport.Received += OnReceived;
    }

    public event Action? Connected;

    public event Action<DisconnectReason>? Disconnected;

    public event Action<Channel, ArraySegment<byte>>? Received;

    public bool IsConnected => _transport.IsConnected;

    public string? PeerIdentity => _transport.PeerIdentity;

    public void Send(Channel channel, ArraySegment<byte> data)
    {
        Add(_sent, channel, data, "Sent");
        _transport.Send(channel, data);
    }

    public void Poll()
    {
        _transport.Poll();
        if (IsConnected && _clock() >= _nextSummary)
        {
            WriteSummary();
        }
    }

    public void Disconnect() => _transport.Disconnect();

    public void Dispose() => _transport.Dispose();

    private void OnConnected()
    {
        Array.Clear(_sent, 0, _sent.Length);
        Array.Clear(_received, 0, _received.Length);
        _nextSummary = _clock() + SummaryInterval;
        _write("Connection open");
        Connected?.Invoke();
    }

    private void OnDisconnected(DisconnectReason reason)
    {
        _write($"Connection closed: {reason}");
        Disconnected?.Invoke(reason);
    }

    private void OnReceived(Channel channel, ArraySegment<byte> data)
    {
        Add(_received, channel, data, "Received");
        Received?.Invoke(channel, data);
    }

    private void Add(Count[] counts, Channel channel, ArraySegment<byte> data, string verb)
    {
        counts[(int)channel].Messages++;
        counts[(int)channel].Bytes += data.Count;
        if (channel == Channel.Movement || data.Count == 0)
        {
            return;
        }

        // Movement and the pieces of a snapshot come in such numbers that they would hide everything else. They are only counted.
        var id = data.Array![data.Offset];
        if (id != MessageTypes.SnapshotChunk.Id && id != MessageTypes.SnapshotProgress.Id)
        {
            _write($"{verb} {s_names[id] ?? $"unknown message {id}"}, {data.Count} bytes");
        }
    }

    private void WriteSummary()
    {
        _nextSummary = _clock() + SummaryInterval;
        _write($"Last {SummaryInterval} seconds: sent {Describe(_sent)}. Received {Describe(_received)}");
    }

    private static string Describe(Count[] counts)
    {
        var text = string.Join(", ", Enumerable.Range(0, counts.Length)
            .Where(channel => counts[channel].Messages > 0)
            .Select(channel => $"{(Channel)channel} {counts[channel].Messages} ({counts[channel].Bytes} bytes)"));
        Array.Clear(counts, 0, counts.Length);
        return text.Length > 0 ? text : "nothing";
    }

    private static string?[] MakeNames()
    {
        var names = new string?[256];
        foreach (var type in MessageTypes.All)
        {
            names[type.Id] = type.Name;
        }

        return names;
    }

    private struct Count
    {
        public int Messages;
        public long Bytes;
    }
}
