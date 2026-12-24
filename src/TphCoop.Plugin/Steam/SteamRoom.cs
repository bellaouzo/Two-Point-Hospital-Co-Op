using System;
using Steamworks;

namespace TphCoop.Plugin.Steam;

/// <summary>
/// A Steam lobby for two friends. It only says who belongs to the session. Everything else goes through
/// <see cref="SteamPeerNetwork"/>. Both classes also run in tools/TphCoop.SteamTest, so they use nothing of the game.
/// </summary>
internal sealed class SteamRoom
{
    /// <summary>Marks a lobby as ours.</summary>
    private const string Mark = "tphcoop";
    private const int Players = 2;

    private readonly Action<string> _log;
    private readonly Action<Exception> _caught;
    private CallResult<LobbyCreated_t>? _onCreated;
    private CallResult<LobbyEnter_t>? _onEntered;
    private CSteamID _lobby;

    /// <summary>An answer from Steam that belongs to an earlier attempt is ignored.</summary>
    private int _attempt;

    /// <param name="log">Gets nothing private.</param>
    /// <param name="caught">Steam's library must not see an exception, because in the game it would report it to the developers.</param>
    public SteamRoom(Action<string> log, Action<Exception> caught)
    {
        _log = log;
        _caught = caught;
    }

    public CSteamID Lobby => _lobby;

    public bool IsOpen => _lobby.IsValid();

    /// <summary>Entering a friend's lobby, without an answer from Steam yet.</summary>
    public bool IsEntering { get; private set; }

    /// <summary>What went wrong, for the player, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>Opens a lobby that only friends can enter.</summary>
    /// <param name="isWanted">Asked when Steam answers. If not, the lobby is closed again.</param>
    /// <param name="failed">There is no lobby. <see cref="Problem"/> says why.</param>
    public void Create(Func<bool> isWanted, Action failed)
    {
        Problem = null;
        var attempt = ++_attempt;
        _onCreated = CallResult<LobbyCreated_t>.Create();
        _onCreated.Set(
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, Players),
            (data, noAnswer) => Try(() => OnCreated(data, noAnswer, attempt == _attempt && isWanted(), failed)));
    }

    /// <summary>Enters a friend's lobby.</summary>
    /// <param name="lobby">From the invite.</param>
    /// <param name="isWanted">Asked when Steam answers. If not, the lobby is left again.</param>
    /// <param name="entered">Gets the host's account. If it does not work, <see cref="Problem"/> says why.</param>
    public void Enter(CSteamID lobby, Func<bool> isWanted, Action<ulong> entered)
    {
        Problem = null;
        IsEntering = true;
        var attempt = ++_attempt;
        _log("Entering a friend's lobby");
        _onEntered = CallResult<LobbyEnter_t>.Create();
        _onEntered.Set(
            SteamMatchmaking.JoinLobby(lobby),
            (data, noAnswer) => Try(() => OnEntered(data, noAnswer, attempt == _attempt && isWanted(), entered)));
    }

    /// <summary>Stops waiting for Steam.</summary>
    public void Cancel()
    {
        _attempt++;
        IsEntering = false;
    }

    public void Leave()
    {
        if (IsOpen)
        {
            SteamMatchmaking.LeaveLobby(_lobby);
            _lobby = CSteamID.Nil;
            _log("Left the lobby");
        }
    }

    /// <summary>Whether this account is the other player in the lobby.</summary>
    public bool Has(ulong player)
    {
        if (!IsOpen)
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

    private void OnCreated(LobbyCreated_t data, bool noAnswer, bool isWanted, Action failed)
    {
        var isOpen = !noAnswer && data.m_eResult == EResult.k_EResultOK;
        if (!isWanted)
        {
            if (isOpen)
            {
                SteamMatchmaking.LeaveLobby(new CSteamID(data.m_ulSteamIDLobby));
            }

            return;
        }

        if (!isOpen)
        {
            _log($"No lobby: {(noAnswer ? "no answer" : data.m_eResult.ToString())}");
            Problem = "Steam could not open a lobby. Check that Steam is online and try again.";
            failed();
            return;
        }

        _lobby = new CSteamID(data.m_ulSteamIDLobby);
        SteamMatchmaking.SetLobbyData(_lobby, Mark, "1");
        _log("Lobby open");
    }

    private void OnEntered(LobbyEnter_t data, bool noAnswer, bool isWanted, Action<ulong> entered)
    {
        var response = noAnswer ? EChatRoomEnterResponse.k_EChatRoomEnterResponseError : (EChatRoomEnterResponse)data.m_EChatRoomEnterResponse;
        var lobby = new CSteamID(data.m_ulSteamIDLobby);
        var isIn = response == EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess;
        var host = isIn ? SteamMatchmaking.GetLobbyOwner(lobby) : CSteamID.Nil;
        if (isWanted)
        {
            Problem = FindProblem(response, lobby, host);
            IsEntering = false;
        }

        _log($"Lobby answer: {response}, {(isWanted && Problem == null ? "connecting" : "not used")}");
        if (isWanted && Problem == null)
        {
            _lobby = lobby;
            entered(host.m_SteamID);
        }
        else if (isIn)
        {
            SteamMatchmaking.LeaveLobby(lobby);
        }
    }

    private static string? FindProblem(EChatRoomEnterResponse response, CSteamID lobby, CSteamID host) => response switch
    {
        EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess when !host.IsValid() || host == SteamUser.GetSteamID() => "Your friend stopped hosting.",
        EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess when SteamMatchmaking.GetLobbyData(lobby, Mark).Length == 0 => "This invite is not for a co-op hospital.",
        EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess => null,
        EChatRoomEnterResponse.k_EChatRoomEnterResponseDoesntExist => "Your friend stopped hosting.",
        EChatRoomEnterResponse.k_EChatRoomEnterResponseFull => "Someone else is already playing with your friend.",
        _ => "Steam could not connect you to your friend. Ask for a new invite.",
    };

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            _caught(exception);
            Problem = "Co-op could not connect through Steam. Details are in coop.log.";
            Cancel();
        }
    }
}
