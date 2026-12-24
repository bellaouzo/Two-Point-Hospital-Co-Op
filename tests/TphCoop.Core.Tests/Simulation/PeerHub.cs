using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Tests.Simulation;

/// <summary>Works like Steam's peer-to-peer packets, in memory: no connections, and nobody is heard before they are accepted.</summary>
internal sealed class PeerHub
{
    private readonly Dictionary<ulong, Peer> _peers = new();

    public double Now { get; set; }

    /// <summary>Nothing gets through any more, and nobody is told.</summary>
    public bool IsCut { get; set; }

    public IPeerNetwork Add(ulong id) => _peers[id] = new Peer(this, id);

    public void Fail(ulong at, ulong other) => _peers[at].Fail(other);

    private sealed class Peer : IPeerNetwork
    {
        private readonly PeerHub _hub;
        private readonly ulong _id;
        private readonly HashSet<ulong> _accepted = new();
        private readonly List<(ulong From, Channel Channel, byte[] Data)> _waiting = new();

        public Peer(PeerHub hub, ulong id)
        {
            _hub = hub;
            _id = id;
        }

        public event Action<ulong>? Requested;

        public event Action<ulong>? Failed;

        public void Accept(ulong peer) => _accepted.Add(peer);

        public void Close(ulong peer) => _accepted.Remove(peer);

        public void Fail(ulong peer) => Failed?.Invoke(peer);

        public bool Send(ulong peer, Channel channel, byte[] data, int size)
        {
            // Sending to someone also accepts what they send back.
            _accepted.Add(peer);
            if (!_hub.IsCut && _hub._peers.TryGetValue(peer, out var other))
            {
                other._waiting.Add((_id, channel, data.Take(size).ToArray()));
                if (!other._accepted.Contains(_id))
                {
                    other.Requested?.Invoke(_id);
                }
            }

            return true;
        }

        public bool TryReceive(Channel channel, ref byte[] buffer, out int size, out ulong peer)
        {
            var index = _waiting.FindIndex(packet => packet.Channel == channel && _accepted.Contains(packet.From));
            if (index < 0)
            {
                size = 0;
                peer = 0;
                return false;
            }

            var next = _waiting[index];
            _waiting.RemoveAt(index);
            if (buffer.Length < next.Data.Length)
            {
                buffer = new byte[next.Data.Length];
            }

            next.Data.CopyTo(buffer, 0);
            size = next.Data.Length;
            peer = next.From;
            return true;
        }

        public void Dispose() => _hub._peers.Remove(_id);
    }
}
