using System;
using System.Collections.Generic;

namespace TphCoop.Core.Transport;

/// <summary>
/// Makes connections on top of <see cref="IPeerNetwork"/>. Every packet starts with a number for the connection, so packets
/// of an earlier one are recognized. The table in docs/PROTOCOL.md describes the packets.
/// </summary>
public sealed class PeerTransport : ITransport
{
    /// <summary>Long, because a game that loads does not answer meanwhile.</summary>
    private const double SilenceTimeout = 20;
    private const double ConnectTimeout = 20;
    private const double KeepAliveInterval = 1;

    /// <summary>With a longer pause between two calls of Poll, it was this side that did not listen.</summary>
    private const double OwnPause = 1;

    private const int MaxAsking = 16;
    private const int NumberSize = 4;
    private const int MainHeader = NumberSize + 1;
    private const int MovementHeader = NumberSize + 4;

    private readonly IPeerNetwork _network;
    private readonly Func<double> _clock;
    private readonly Func<ulong, bool>? _mayJoin;
    private readonly HashSet<ulong> _asking = new();
    private readonly Predicate<ulong> _acceptIfAllowed;
    private byte[] _in = new byte[2048];
    private byte[] _out = new byte[2048];
    private ulong _peer;
    private uint _number;
    private uint _movementSent;
    private uint _movementReceived;
    private double _heard;
    private double _nextKeepAlive;
    private double _lastPoll;
    private bool _isOpening;
    private bool _finished;

    private PeerTransport(IPeerNetwork network, Func<double> clock, Func<ulong, bool>? mayJoin)
    {
        _network = network;
        _clock = clock;
        _mayJoin = mayJoin;
        _lastPoll = clock();
        _acceptIfAllowed = AcceptIfAllowed;
        network.Requested += OnRequested;
        network.Failed += OnFailed;
    }

    private enum Kind : byte
    {
        Data = 0,
        Open = 1,
        Opened = 2,
        Closed = 3,
        Full = 4,
    }

    public event Action? Connected;

    public event Action<DisconnectReason>? Disconnected;

    public event Action<Channel, ArraySegment<byte>>? Received;

    public bool IsConnected { get; private set; }

    public string? PeerIdentity => IsConnected ? _peer.ToString() : null;

    /// <param name="network">Belongs to the transport from now on.</param>
    /// <param name="clock">Seconds on a clock that never stops or goes back.</param>
    /// <param name="mayJoin">Asked for everyone who sends something. Nobody else is ever answered.</param>
    public static PeerTransport Host(IPeerNetwork network, Func<double> clock, Func<ulong, bool> mayJoin) => new(network, clock, mayJoin);

    public static PeerTransport Join(IPeerNetwork network, Func<double> clock, ulong host) => new(network, clock, null)
    {
        _peer = host,
        _isOpening = true,
    };

    public void Send(Channel channel, ArraySegment<byte> data)
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException("Not connected.");
        }

        if (data.Count > TransportLimits.For(channel))
        {
            throw new ArgumentException($"{data.Count} bytes are too many for the {channel} channel.", nameof(data));
        }

        SendPacket(_peer, _number, channel, Kind.Data, data);
    }

    public void Poll()
    {
        if (_finished)
        {
            return;
        }

        var now = _clock();
        if (now - _lastPoll > OwnPause)
        {
            _heard += now - _lastPoll;
        }

        _lastPoll = now;
        if (_isOpening && _number == 0)
        {
            Open(now);
        }

        // The first packet can arrive before the lobby shows its sender as a member.
        if (_asking.Count > 0)
        {
            _asking.RemoveWhere(_acceptIfAllowed);
        }

        Receive(Channel.Main);
        if (IsConnected)
        {
            Receive(Channel.Movement);
        }

        if (IsConnected)
        {
            Receive(Channel.Bulk);
        }

        KeepAlive(now);
    }

    public void Disconnect()
    {
        if (IsConnected)
        {
            SendPacket(_peer, _number, Channel.Main, Kind.Closed, default);
            if (IsConnected)
            {
                Close(DisconnectReason.Local);
            }
        }
    }

    public void Dispose()
    {
        if (_finished)
        {
            return;
        }

        Disconnect();
        _finished = true;
        _network.Requested -= OnRequested;
        _network.Failed -= OnFailed;
        _network.Dispose();
    }

    private void Open(double now)
    {
        _number = NewNumber();
        _heard = now;
        SendPacket(_peer, _number, Channel.Main, Kind.Open, default);
    }

    private void KeepAlive(double now)
    {
        if (_isOpening && now - _heard > ConnectTimeout)
        {
            Close(DisconnectReason.Unreachable);
        }
        else if (IsConnected && now - _heard > SilenceTimeout)
        {
            Close(DisconnectReason.TimedOut);
        }
        else if (IsConnected && now >= _nextKeepAlive)
        {
            _nextKeepAlive = now + KeepAliveInterval;
            SendPacket(_peer, _number, Channel.Movement, Kind.Data, default);
        }
    }

    private void Receive(Channel channel)
    {
        while (!_finished && _network.TryReceive(channel, ref _in, out var size, out var peer))
        {
            if (size < NumberSize)
            {
                continue;
            }

            var number = ReadNumber(0);
            if (channel == Channel.Main)
            {
                OnMain(peer, number, size);
            }
            else if (IsConnected && peer == _peer && number == _number)
            {
                _heard = _lastPoll;
                OnOther(channel, size);
            }

            // The rest of the other channels waits in the network until there is a connection again.
            if (channel != Channel.Main && !IsConnected)
            {
                return;
            }
        }
    }

    private void OnMain(ulong peer, uint number, int size)
    {
        if (size < MainHeader || number == 0)
        {
            return;
        }

        var kind = (Kind)_in[NumberSize];
        if (_mayJoin != null && kind == Kind.Open)
        {
            OnOpen(peer, number);
            return;
        }

        if (peer != _peer || number != _number)
        {
            return;
        }

        _heard = _lastPoll;
        switch (kind)
        {
            case Kind.Opened when _isOpening:
                Start();
                break;
            case Kind.Full when _isOpening:
                Close(DisconnectReason.Full);
                break;
            case Kind.Closed when IsConnected || _isOpening:
                Close(DisconnectReason.Remote);
                break;
            case Kind.Data when IsConnected:
                Deliver(Channel.Main, MainHeader, size);
                break;
        }
    }

    private void OnOpen(ulong peer, uint number)
    {
        if (!_mayJoin!(peer))
        {
            _network.Close(peer);
            return;
        }

        if (IsConnected && peer != _peer)
        {
            SendPacket(peer, number, Channel.Main, Kind.Full, default);
            return;
        }

        if (IsConnected && number == _number)
        {
            return;
        }

        if (IsConnected)
        {
            // The same player starts again, so their side of the old connection is already gone.
            Close(DisconnectReason.TimedOut);
        }

        _peer = peer;
        _number = number;
        SendPacket(peer, number, Channel.Main, Kind.Opened, default);
        Start();
    }

    private void OnOther(Channel channel, int size)
    {
        if (channel == Channel.Bulk)
        {
            Deliver(channel, NumberSize, size);
            return;
        }

        if (size < MovementHeader)
        {
            return;
        }

        var order = ReadNumber(NumberSize);
        if (order > _movementReceived)
        {
            _movementReceived = order;
            Deliver(channel, MovementHeader, size);
        }
    }

    private void Deliver(Channel channel, int header, int size)
    {
        if (size - header > TransportLimits.For(channel))
        {
            Disconnect();
        }
        else if (size > header)
        {
            Received?.Invoke(channel, new ArraySegment<byte>(_in, header, size - header));
        }
    }

    private void Start()
    {
        _isOpening = false;
        IsConnected = true;
        _movementSent = _movementReceived = 0;
        _heard = _lastPoll;
        _nextKeepAlive = _lastPoll;
        Connected?.Invoke();
    }

    private void OnRequested(ulong peer)
    {
        if (!AcceptIfAllowed(peer) && _mayJoin != null && _asking.Count < MaxAsking)
        {
            _asking.Add(peer);
        }
    }

    private bool AcceptIfAllowed(ulong peer)
    {
        if (_mayJoin != null ? !_mayJoin(peer) : peer != _peer)
        {
            return false;
        }

        _network.Accept(peer);
        return true;
    }

    private void OnFailed(ulong peer)
    {
        if (peer == _peer && (IsConnected || _isOpening))
        {
            Close(IsConnected ? DisconnectReason.TimedOut : DisconnectReason.Unreachable);
        }
    }

    private void Close(DisconnectReason reason)
    {
        IsConnected = false;
        _isOpening = false;
        _network.Close(_peer);
        _peer = 0;
        Disconnected?.Invoke(reason);
    }

    private void SendPacket(ulong peer, uint number, Channel channel, Kind kind, ArraySegment<byte> data)
    {
        var header = channel switch
        {
            Channel.Main => MainHeader,
            Channel.Movement => MovementHeader,
            _ => NumberSize,
        };
        var size = header + data.Count;
        if (_out.Length < size)
        {
            _out = new byte[size * 2];
        }

        WriteNumber(0, number);
        if (channel == Channel.Main)
        {
            _out[NumberSize] = (byte)kind;
        }
        else if (channel == Channel.Movement)
        {
            WriteNumber(NumberSize, ++_movementSent);
        }

        if (data.Count > 0)
        {
            Buffer.BlockCopy(data.Array!, data.Offset, _out, header, data.Count);
        }

        // Something that has to arrive was lost, so the two sides would no longer agree.
        if (!_network.Send(peer, channel, _out, size) && channel != Channel.Movement && peer == _peer)
        {
            OnFailed(peer);
        }
    }

    private uint ReadNumber(int at) => (uint)(_in[at] | (_in[at + 1] << 8) | (_in[at + 2] << 16) | (_in[at + 3] << 24));

    private void WriteNumber(int at, uint number)
    {
        _out[at] = (byte)number;
        _out[at + 1] = (byte)(number >> 8);
        _out[at + 2] = (byte)(number >> 16);
        _out[at + 3] = (byte)(number >> 24);
    }

    private static uint NewNumber() => BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(), 0) | 1;
}
