using System;
using System.Collections;
using BepInEx.Logging;
using TH20;
using TphCoop.Core.Development;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin.Development;

/// <summary>The steps of a scripted test run that connect two copies on this PC.</summary>
internal sealed class DevSession
{
    private readonly ManualLogSource _log = PluginLog.For("Script");
    private readonly SessionRunner _runner;

    private readonly InviteFlow _invites;

    public DevSession(SessionRunner runner, InviteFlow invites)
    {
        _runner = runner;
        _invites = invites;
    }

    /// <summary>What to get wrong in the handshake, to see how it is refused.</summary>
    public string Pretend { get; set; } = "nothing";

    /// <summary>One of the connections in docs/TESTING.md, or empty for a perfect one.</summary>
    public string Network { get; set; } = "";

    public IEnumerator Host(App app, string password)
    {
        _runner.Begin(CoopSession.Host(Follow(DirectIpTransport.Host(thisPcOnly: true)), Describe(app, "Host"), password));
        yield break;
    }

    public IEnumerator Join(App app, string password)
    {
        // The other copy may still be starting, so an address where nobody answers is tried again.
        while (true)
        {
            var session = CoopSession.Join(Follow(DirectIpTransport.Join("127.0.0.1")), Describe(app, "Client"), password);
            _runner.Begin(session);
            while (session.State != SessionState.Joined && _runner.Current != null)
            {
                yield return null;
            }

            if (_runner.LastEnd?.Reason != EndReason.NoAnswer)
            {
                yield break;
            }
        }
    }

    private ITransport Follow(ITransport transport) => Traffic.Follow(
        SlowTransport.Find(Network) is { } slow
            ? new SlowTransport(transport, () => Time.realtimeSinceStartupAsDouble, slow.RoundTrip, slow.Loss)
            : transport);

    public IEnumerator WaitJoined()
    {
        while (_runner.Current is not { State: SessionState.Joined, RoundTrip: not null })
        {
            yield return null;
        }

        _log.LogInfo($"Messages arrive on both channels, round trip {_runner.Current.RoundTrip} ms");
    }

    public IEnumerator WaitTogether()
    {
        while (!_runner.IsTogether)
        {
            yield return null;
        }
    }

    public IEnumerator WaitEnded()
    {
        while (_runner.Current is { State: SessionState.Joined })
        {
            yield return null;
        }
    }

    /// <summary>Like accepting a Steam invite, but the other copy on this PC is the friend.</summary>
    public IEnumerator AcceptInvite(App app)
    {
        _invites.Accept(() =>
        {
            _runner.WantsMenu = true;
            _runner.Begin(CoopSession.Join(Traffic.Follow(DirectIpTransport.Join("127.0.0.1")), Describe(app, "Client"), ""));
        });
        yield break;
    }

    public IEnumerator StopJoining()
    {
        _runner.Current?.StopJoining();
        yield break;
    }

    public IEnumerator Leave()
    {
        _runner.Current?.Leave();
        while (_runner.Current != null)
        {
            yield return null;
        }
    }

    private PlayerIdentity Describe(App app, string name)
    {
        var me = LocalPlayer.Describe(app, name);
        switch (Pretend)
        {
            case "protocol":
                me.Protocol = MessageTypes.ProtocolVersion + 1;
                break;
            case "mod":
                me.ModVersion = "9.9.9";
                break;
            case "game":
                me.GameVersion = "1.0.0";
                break;
            case "code":
                me.CodeHash = new byte[Hello.HashSize];
                break;
            case "content":
                me.ContentHash = new byte[Hello.HashSize];
                break;
        }

        _log.LogInfo($"Content {BitConverter.ToString(me.ContentHash, 0, 4)}, {app.AssetIDs.Count} pieces");
        return me;
    }
}
