using System;
using System.Collections.Generic;
using Steamworks;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Steam;

namespace TphCoop.SteamTest;

/// <summary>The mod's Steam network, and one more channel for trying packet sizes.</summary>
internal sealed class SteamLink : ILink
{
    /// <summary>The mod uses 0 to 2.</summary>
    private const int ProbeChannel = 3;

    private readonly Func<double> _clock;
    private readonly Action<Exception> _caught;
    private readonly List<(double Time, Action Action)> _later = new();

    public SteamLink(Func<double> clock, Action<Exception> caught)
    {
        _clock = clock;
        _caught = caught;
    }

    public IPeerNetwork OpenNetwork() =>
        new SteamPeerNetwork(action => _later.Add((_clock() + SteamPeerNetwork.SecondsBeforeClosing, action)), _caught);

    /// <summary>Does what the mod's network asked to be done a moment later.</summary>
    public void Update()
    {
        for (var i = _later.Count - 1; i >= 0; i--)
        {
            if (_clock() >= _later[i].Time)
            {
                var action = _later[i].Action;
                _later.RemoveAt(i);
                action();
            }
        }
    }

    public bool Send(ulong peer, byte[] data, bool isReliable) => SteamNetworking.SendP2PPacket(
        new CSteamID(peer), data, (uint)data.Length, isReliable ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliable, ProbeChannel);

    public byte[]? Receive()
    {
        if (!SteamNetworking.IsP2PPacketAvailable(out var size, ProbeChannel))
        {
            return null;
        }

        var data = new byte[size];
        return SteamNetworking.ReadP2PPacket(data, size, out _, out _, ProbeChannel) ? data : null;
    }

    // The address in the answer is private and stays out.
    public string DescribeWay(ulong peer) =>
        !SteamNetworking.GetP2PSessionState(new CSteamID(peer), out var state) || state.m_bConnectionActive == 0 ? "an unknown way"
        : state.m_bUsingRelay != 0 ? "through a Steam relay" : "directly";
}
