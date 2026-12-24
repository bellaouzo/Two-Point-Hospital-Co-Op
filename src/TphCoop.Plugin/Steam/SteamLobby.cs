using System;
using System.Collections;
using BepInEx.Logging;
using Steamworks;
using TH20;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin.Steam;

/// <summary>
/// Brings two Steam friends together in the game: the host opens a lobby and invites, and the friend enters it.
/// </summary>
internal sealed class SteamLobby : MonoBehaviour
{
    private readonly ManualLogSource _log = PluginLog.For("Steam");
    private App _app = null!;
    private SessionRunner _runner = null!;
    private InviteFlow _invites = null!;
    private Callback<GameLobbyJoinRequested_t>? _onInvite;
    private SteamRoom _room = null!;

    /// <summary>False without Steam. Nothing else in this class may be used then.</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>Entering a friend's lobby. The session starts after that.</summary>
    public bool IsEntering => _room.IsEntering;

    /// <summary>What went wrong before there was a session, or null.</summary>
    public string? Problem => _room.Problem;

    /// <summary>This player hosts through Steam, and there is still room.</summary>
    public bool CanInvite => _room.IsOpen && _runner.Current is { IsHost: true, FriendName: null };

    public static SteamLobby Prepare(GameObject host, SessionRunner runner, InviteFlow invites)
    {
        var lobby = host.AddComponent<SteamLobby>();
        lobby._runner = runner;
        lobby._room = new SteamRoom(text => lobby._log.LogInfo(text), exception => PluginLog.Caught(nameof(SteamRoom), exception));
        lobby._invites = invites;
        MainMenuPatch.Reached += app =>
        {
            lobby._app = app;
            lobby.CheckAvailable();
        };
        return lobby;
    }

    public void CheckAvailable()
    {
        IsAvailable = SteamCheck.IsAvailable();
        if (IsAvailable && _onInvite == null)
        {
            _onInvite = Callback<GameLobbyJoinRequested_t>.Create(data => _invites.Accept(() => Enter(data.m_steamIDLobby)));
            _log.LogInfo("Steam is available");
        }
    }

    /// <summary>Starts a session at once. The lobby follows a moment later.</summary>
    public void Host()
    {
        _runner.Begin(CoopSession.Host(Traffic.Follow(PeerTransport.Host(MakeNetwork(), Clock, _room.Has)), LocalPlayer.Describe(_app), ""));
        _room.Create(() => _runner.Current != null, () => _runner.Current?.Leave());
    }

    /// <summary>Opens Steam's window with the friends list, or tells the player why it cannot open.</summary>
    public void Invite()
    {
        if (!_room.IsOpen)
        {
            _app.MessageBox.Show("Co-op", "Steam is still getting ready. Try again in a moment.", "OK");
        }
        else if (!SteamUtils.IsOverlayEnabled())
        {
            _app.MessageBox.Show(
                "Co-op",
                "The Steam overlay is off, so the invite window cannot open. Turn the overlay on in Steam's settings, "
                    + "or let your friend choose \"Join Game\" at your name in their friends list.",
                "OK");
        }
        else
        {
            SteamFriends.ActivateGameOverlayInviteDialog(_room.Lobby);
        }
    }

    /// <summary>Stops entering a lobby.</summary>
    public void Cancel() => _room.Cancel();

    private void Enter(CSteamID lobby)
    {
        _runner.WantsMenu = true;
        _room.Enter(lobby, () => _runner.Current == null, host => _runner.Begin(CoopSession.Join(
            Traffic.Follow(PeerTransport.Join(MakeNetwork(), Clock, host)), LocalPlayer.Describe(_app), "")));
    }

    private void Update()
    {
        if (_runner.Current == null)
        {
            _room.Leave();
        }
    }

    private void OnApplicationQuit() => _room.Leave();

    private SteamPeerNetwork MakeNetwork() => new(
        action => StartCoroutine(Later(action)), exception => PluginLog.Caught(nameof(SteamPeerNetwork), exception));

    private static IEnumerator Later(Action action)
    {
        yield return new WaitForSecondsRealtime(SteamPeerNetwork.SecondsBeforeClosing);
        action();
    }

    private static double Clock() => Time.realtimeSinceStartupAsDouble;
}
