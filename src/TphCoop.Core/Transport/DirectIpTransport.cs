using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using LiteNetLib;
using LiteNetLib.Utils;

namespace TphCoop.Core.Transport;

/// <summary>Connects two players by address, for LAN, for testing and for playing without Steam.</summary>
public sealed class DirectIpTransport : ITransport
{
    public const int DefaultPort = 28018;

    // Keeps other programs out. It never changes with the version, because the handshake explains a wrong version.
    private const string Key = "tphcoop";
    private const byte FullCode = 1;
    private const byte BulkChannelNumber = 1;

    private readonly NetManager _network;
    private Task<IPAddress[]>? _lookup;
    private int _remotePort;
    private NetPeer? _peer;
    private bool _finished;

    private DirectIpTransport()
    {
        var events = new EventBasedNetListener();
        events.ConnectionRequestEvent += OnRequest;
        events.PeerConnectedEvent += OnConnected;
        events.PeerDisconnectedEvent += OnDisconnected;
        events.NetworkReceiveEvent += OnReceived;
        _network = new NetManager(events) { ChannelsCount = 2, AutoRecycle = true };
    }

    public event Action? Connected;

    public event Action<DisconnectReason>? Disconnected;

    public event Action<Channel, ArraySegment<byte>>? Received;

    public bool IsConnected { get; private set; }

    public string? PeerIdentity => IsConnected ? _peer?.Address.ToString() : null;

    /// <summary>The port this side really uses.</summary>
    public int Port => _network.LocalPort;

    /// <param name="port">0 picks a free one.</param>
    /// <param name="thisPcOnly">Accepts players on this PC only, so that Windows does not ask about its firewall.</param>
    /// <exception cref="IOException">The port is already in use.</exception>
    public static DirectIpTransport Host(int port = DefaultPort, bool thisPcOnly = false)
    {
        var transport = new DirectIpTransport();
        return transport.Start(thisPcOnly, port)
            ? transport
            : throw new IOException($"Port {port} is already used by another program.");
    }

    /// <param name="address">An IP address or a name.</param>
    public static DirectIpTransport Join(string address, int port = DefaultPort)
    {
        // Looking up a name can take seconds, so it must not happen on the game's main thread.
        return new DirectIpTransport
        {
            _remotePort = port,
            _lookup = IPAddress.TryParse(address, out var ip)
                ? Task.FromResult(new[] { ip })
                : Task.Run(() => Dns.GetHostAddresses(address)),
        };
    }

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

        _peer!.Send(
            data.Array,
            data.Offset,
            data.Count,
            channel == Channel.Bulk ? BulkChannelNumber : (byte)0,
            channel == Channel.Movement ? DeliveryMethod.Sequenced : DeliveryMethod.ReliableOrdered);
    }

    public void Poll()
    {
        if (_lookup is { IsCompleted: true } lookup)
        {
            _lookup = null;
            Connect(lookup);
        }

        if (!_finished)
        {
            _network.PollEvents();
        }
    }

    public void Disconnect()
    {
        if (IsConnected)
        {
            _network.DisconnectPeer(_peer);
            Close(DisconnectReason.Local);
        }
    }

    public void Dispose()
    {
        Disconnect();
        _finished = true;
        _lookup = null;
        _network.Stop();
    }

    private bool Start(bool thisPcOnly, int port) => thisPcOnly
        ? _network.Start(IPAddress.Loopback, IPAddress.IPv6Loopback, port)
        : _network.Start(port);

    private void Connect(Task<IPAddress[]> lookup)
    {
        // Older home networks often have an IPv6 address that leads nowhere.
        var address = lookup.Status == TaskStatus.RanToCompletion
            ? lookup.Result.OrderBy(ip => ip.AddressFamily == AddressFamily.InterNetwork ? 0 : 1).FirstOrDefault()
            : null;

        // Reading the error keeps the runtime from reporting it later as one that nobody handled.
        _ = lookup.Exception;
        if (address == null || !Start(IPAddress.IsLoopback(address), 0))
        {
            Close(DisconnectReason.Unreachable);
            return;
        }

        _peer = _network.Connect(new IPEndPoint(address, _remotePort), Key);
    }

    private void OnRequest(ConnectionRequest request)
    {
        if (!request.Data.TryGetString(out var key) || key != Key)
        {
            request.RejectForce();
        }
        else if (_peer != null)
        {
            request.Reject(new[] { FullCode });
        }
        else
        {
            _peer = request.Accept();
        }
    }

    private void OnConnected(NetPeer peer)
    {
        if (peer == _peer)
        {
            IsConnected = true;
            Connected?.Invoke();
        }
    }

    private void OnDisconnected(NetPeer peer, DisconnectInfo info)
    {
        if (peer != _peer)
        {
            return;
        }

        Close(info.Reason switch
        {
            LiteNetLib.DisconnectReason.Timeout => DisconnectReason.TimedOut,
            LiteNetLib.DisconnectReason.RemoteConnectionClose => DisconnectReason.Remote,
            LiteNetLib.DisconnectReason.ConnectionRejected when IsFull(info.AdditionalData) => DisconnectReason.Full,
            LiteNetLib.DisconnectReason.ConnectionRejected or LiteNetLib.DisconnectReason.InvalidProtocol => DisconnectReason.Refused,
            _ => IsConnected ? DisconnectReason.TimedOut : DisconnectReason.Unreachable,
        });
    }

    private static bool IsFull(NetDataReader? data) => data is { AvailableBytes: 1 } && data.PeekByte() == FullCode;

    private void OnReceived(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod method)
    {
        // Packets that arrived before the connection was closed can still be waiting.
        if (peer != _peer || !IsConnected)
        {
            return;
        }

        var channel = method == DeliveryMethod.Sequenced ? Channel.Movement
            : channelNumber == BulkChannelNumber ? Channel.Bulk
            : Channel.Main;
        if (reader.AvailableBytes > TransportLimits.For(channel))
        {
            Disconnect();
            return;
        }

        Received?.Invoke(channel, new ArraySegment<byte>(reader.RawData, reader.Position, reader.AvailableBytes));
    }

    private void Close(DisconnectReason reason)
    {
        IsConnected = false;
        _peer = null;
        Disconnected?.Invoke(reason);
    }
}
