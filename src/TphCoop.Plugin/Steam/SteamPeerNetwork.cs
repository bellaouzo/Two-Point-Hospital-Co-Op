using System;
using System.Collections;
using System.Collections.Generic;
using Steamworks;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Steam;

/// <summary>Packets between Steam accounts. The game itself uses none, and it runs the Steam callbacks on the main thread.</summary>
internal sealed class SteamPeerNetwork : IPeerNetwork
{
    /// <summary>Closing drops whatever is still on its way, such as the goodbye.</summary>
    private const float SecondsBeforeClosing = 2;

    private static SteamPeerNetwork? s_current;

    private readonly MonoBehaviour _owner;
    private readonly HashSet<ulong> _open = new();
    private readonly Callback<P2PSessionRequest_t> _onRequest;
    private readonly Callback<P2PSessionConnectFail_t> _onFail;

    /// <param name="owner">Runs the delayed closing, so it has to live longer than the session.</param>
    public SteamPeerNetwork(MonoBehaviour owner)
    {
        _owner = owner;
        s_current = this;
        SteamNetworking.AllowP2PPacketRelay(true);
        _onRequest = Callback<P2PSessionRequest_t>.Create(data => Raise(Requested, data.m_steamIDRemote));
        _onFail = Callback<P2PSessionConnectFail_t>.Create(data => Raise(Failed, data.m_steamIDRemote));
    }

    public event Action<ulong>? Requested;

    public event Action<ulong>? Failed;

    public void Accept(ulong peer)
    {
        _open.Add(peer);
        SteamNetworking.AcceptP2PSessionWithUser(new CSteamID(peer));
    }

    public void Close(ulong peer)
    {
        if (_open.Remove(peer))
        {
            _owner.StartCoroutine(CloseLater(peer));
        }
    }

    public bool Send(ulong peer, Channel channel, byte[] data, int size)
    {
        // Sending opens the session by itself.
        _open.Add(peer);
        return SteamNetworking.SendP2PPacket(
            new CSteamID(peer),
            data,
            (uint)size,
            channel == Channel.Movement ? EP2PSend.k_EP2PSendUnreliable : EP2PSend.k_EP2PSendReliable,
            Number(channel));
    }

    public bool TryReceive(Channel channel, ref byte[] buffer, out int size, out ulong peer)
    {
        size = 0;
        peer = 0;
        if (!SteamNetworking.IsP2PPacketAvailable(out var waiting, Number(channel)))
        {
            return false;
        }

        if (buffer.Length < waiting)
        {
            buffer = new byte[waiting];
        }

        if (!SteamNetworking.ReadP2PPacket(buffer, (uint)buffer.Length, out var read, out var sender, Number(channel)))
        {
            return false;
        }

        size = (int)read;
        peer = sender.m_SteamID;
        return true;
    }

    public void Dispose()
    {
        _onRequest.Dispose();
        _onFail.Dispose();
        foreach (var peer in _open)
        {
            _owner.StartCoroutine(CloseLater(peer));
        }

        _open.Clear();
        s_current = s_current == this ? null : s_current;
    }

    private static int Number(Channel channel) => channel switch
    {
        Channel.Main => 0,
        Channel.Movement => 1,
        _ => 2,
    };

    private static IEnumerator CloseLater(ulong peer)
    {
        yield return new WaitForSecondsRealtime(SecondsBeforeClosing);

        // The same player may be back already.
        if (s_current?._open.Contains(peer) != true)
        {
            SteamNetworking.CloseP2PSessionWithUser(new CSteamID(peer));
        }
    }

    /// <summary>Steam's library would report an exception to the game's developers.</summary>
    private static void Raise(Action<ulong>? handler, CSteamID peer)
    {
        try
        {
            handler?.Invoke(peer.m_SteamID);
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(SteamPeerNetwork), exception);
        }
    }
}
