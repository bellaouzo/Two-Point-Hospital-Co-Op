using System;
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
/// Brings two Steam friends together: the host opens a lobby and invites, and the friend enters it. The lobby only says who
/// belongs to the session. Everything else goes through <see cref="SteamPeerNetwork"/>.
/// </summary>
internal sealed class SteamLobby : MonoBehaviour
{
    /// <summary>Marks a lobby as ours.</summary>
    private const string Mark = "tphcoop";
    private const int Players = 2;

    private readonly ManualLogSource _log = PluginLog.For("Steam");
    private App _app = null!;
    private SessionRunner _runner = null!;
    private InviteFlow _invites = null!;
    private Callback<GameLobbyJoinRequested_t>? _onInvite;
    private CallResult<LobbyCreated_t>? _onCreated;
    private CallResult<LobbyEnter_t>? _onEntered;
    private CSteamID _lobby;

    /// <summary>An answer from Steam that belongs to an earlier attempt is ignored.</summary>
    private int _attempt;

    /// <summary>False without Steam. Nothing else in this class may be used then.</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>Entering a friend's lobby. The session starts after that.</summary>
    public bool IsEntering { get; private set; }

    /// <summary>What went wrong before there was a session, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>This player hosts through Steam, and there is still room.</summary>
    public bool CanInvite => _lobby.IsValid() && _runner.Current is { IsHost: true, FriendName: null };

    public static SteamLobby Prepare(GameObject host, SessionRunner runner, InviteFlow invites)
    {
        var lobby = host.AddComponent<SteamLobby>();
        lobby._runner = runner;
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
        Problem = null;
        var attempt = ++_attempt;
        _runner.Begin(CoopSession.Host(
            Traffic.Follow(PeerTransport.Host(new SteamPeerNetwork(this), Clock, IsInLobby)), LocalPlayer.Describe(_app), ""));
        _onCreated = CallResult<LobbyCreated_t>.Create();
        _onCreated.Set(
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Players),
            (data, failed) => Try(() => OnCreated(attempt, data, failed)));
    }

    /// <summary>Opens Steam's window with the friends list, or tells the player why it cannot open.</summary>
    public void Invite()
    {
        if (!_lobby.IsValid())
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
            SteamFriends.ActivateGameOverlayInviteDialog(_lobby);
        }
    }

    /// <summary>Stops entering a lobby.</summary>
    public void Cancel()
    {
        _attempt++;
        IsEntering = false;
    }

    private void Enter(CSteamID lobby)
    {
        Problem = null;
        IsEntering = true;
        _runner.WantsMenu = true;
        var attempt = ++_attempt;
        _log.LogInfo("Entering a friend's lobby");
        _onEntered = CallResult<LobbyEnter_t>.Create();
        _onEntered.Set(SteamMatchmaking.JoinLobby(lobby), (data, failed) => Try(() => OnEntered(attempt, data, failed)));
    }

    private void OnCreated(int attempt, LobbyCreated_t data, bool failed)
    {
        var isOpen = !failed && data.m_eResult == EResult.k_EResultOK;
        if (attempt != _attempt || _runner.Current == null)
        {
            if (isOpen)
            {
                SteamMatchmaking.LeaveLobby(new CSteamID(data.m_ulSteamIDLobby));
            }

            return;
        }

        if (!isOpen)
        {
            _log.LogWarning($"No lobby: {(failed ? "no answer" : data.m_eResult.ToString())}");
            Problem = "Steam could not open a lobby. Check that Steam is online and try again.";
            _runner.Current.Leave();
            return;
        }

        _lobby = new CSteamID(data.m_ulSteamIDLobby);
        SteamMatchmaking.SetLobbyData(_lobby, Mark, "1");
        _log.LogInfo("Lobby open");
    }

    private void OnEntered(int attempt, LobbyEnter_t data, bool failed)
    {
        var response = failed ? EChatRoomEnterResponse.k_EChatRoomEnterResponseError : (EChatRoomEnterResponse)data.m_EChatRoomEnterResponse;
        var lobby = new CSteamID(data.m_ulSteamIDLobby);
        var isIn = response == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
        var host = isIn ? SteamMatchmaking.GetLobbyOwner(lobby) : CSteamID.Nil;
        var isWanted = attempt == _attempt && _runner.Current == null;
        if (isWanted)
        {
            Problem = response switch
            {
                EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess when !host.IsValid() || host == SteamUser.GetSteamID() => "Your friend stopped hosting.",
                EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess when SteamMatchmaking.GetLobbyData(lobby, Mark).Length == 0 => "This invite is not for a co-op hospital.",
                EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess => null,
                EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => "Your friend stopped hosting.",
                EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => "Someone else is already playing with your friend.",
                _ => "Steam could not connect you to your friend. Ask for a new invite.",
            };
            IsEntering = false;
        }

        _log.LogInfo($"Lobby answer: {response}, {(isWanted && Problem == null ? "connecting" : "not used")}");
        if (isWanted && Problem == null)
        {
            _lobby = lobby;
            _runner.Begin(CoopSession.Join(
                Traffic.Follow(PeerTransport.Join(new SteamPeerNetwork(this), Clock, host.m_SteamID)), LocalPlayer.Describe(_app), ""));
        }
        else if (isIn)
        {
            SteamMatchmaking.LeaveLobby(lobby);
        }
    }

    private void Update()
    {
        if (_lobby.IsValid() && _runner.Current == null)
        {
            LeaveLobby();
        }
    }

    private void OnApplicationQuit()
    {
        if (_lobby.IsValid())
        {
            LeaveLobby();
        }
    }

    private void LeaveLobby()
    {
        SteamMatchmaking.LeaveLobby(_lobby);
        _lobby = CSteamID.Nil;
        _log.LogInfo("Left the lobby");
    }

    private bool IsInLobby(ulong player)
    {
        if (!_lobby.IsValid())
        {
            return false;
        }

        for (var i = SteamMatchmaking.GetNumLobbyMembers(_lobby) - 1; i >= 0; i--)
        {
            if (SteamMatchmaking.GetLobbyMemberByIndex(_lobby, i).m_SteamID == player)
            {
                return player != SteamUser.GetSteamID().m_SteamID;
            }
        }

        return false;
    }

    private static double Clock() => Time.realtimeSinceStartupAsDouble;

    /// <summary>Steam's library would report an exception to the game's developers.</summary>
    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(SteamLobby), exception);
            Problem = "Co-op could not connect through Steam. Details are in coop.log.";
            Cancel();
        }
    }
}
