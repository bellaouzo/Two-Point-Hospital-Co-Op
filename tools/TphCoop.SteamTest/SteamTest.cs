using System;
using System.Collections.Generic;
using Steamworks;
using TphCoop.Core;
using TphCoop.Core.Session;
using TphCoop.Plugin.Steam;

namespace TphCoop.SteamTest;

/// <summary>Leads the player through the test: host and invite, or accept an invite.</summary>
internal sealed class SteamTest : IDisposable
{
    private readonly Report _report;
    private readonly Func<double> _clock;
    private readonly SteamRoom _room;
    private readonly SteamLink _link;
    private readonly Callback<GameLobbyJoinRequested_t> _onInvite;
    private IReadOnlyList<CSteamID> _friends = Array.Empty<CSteamID>();
    private HostSide? _host;
    private GuestSide? _guest;
    private bool _wasOpen;
    private bool _wasEntering;
    private bool _toldDone;
    private bool _wasJoined;
    private int _guestVisits;
    private string _typed = "";

    public SteamTest(Report report, Func<double> clock)
    {
        _report = report;
        _clock = clock;
        void Caught(Exception exception) => report.Check(false, $"No error in the mod's code ({exception.GetType().Name}: {exception.Message})");
        _room = new SteamRoom(report.Write, Caught);
        _link = new SteamLink(clock, Caught);
        _onInvite = Callback<GameLobbyJoinRequested_t>.Create(data => Accept(data.m_steamIDLobby));
        report.Write($"Steam connection test, mod {ModInfo.Version}, Windows {Environment.OSVersion.Version}");
        Report.Say("\nBoth of you start this program first. Then one of you hosts.\n");
        ShowStart();
    }

    /// <summary>Returns false when the player is done.</summary>
    public bool Update()
    {
        var now = _clock();
        _link.Update();
        _host?.Update(now);
        _guest?.Update(now);
        FollowRoom();
        if (_guest is { Session.State: SessionState.Closed })
        {
            _guest.Dispose();
            _guest = null;
            _room.Leave();
            Report.Say("");
            ShowStart();
        }

        var isJoined = _host is { IsJoined: true };
        if (_wasJoined && !isJoined)
        {
            _toldDone = false;
            ShowFriends();
        }

        _wasJoined = isJoined;
        if (_host is { IsDone: true } && isJoined && !_toldDone)
        {
            _toldDone = true;
            Report.Say("\nThe automatic part is done. Still to test:");
            Report.Say("  1. Stay connected, for an hour if you can. A line shows up every minute.");
            Report.Say("  2. Your friend types L to leave. Then invite them again.");
            Report.Say("  Q ends the test and writes the summary.\n");
        }

        return ReadLine() is not { } line || Do(line.Trim().ToUpperInvariant());
    }

    public void Finish()
    {
        if (_host != null)
        {
            _report.Write($"Longest connection: {_host.Longest / 60:0.0} minutes");
            _report.Expect(_host.Joins >= 2, "A friend can come back with a second invite");
            _report.Expect(_host.Longest >= 3600, "One connection lasts an hour");
        }

        _host?.Session.Leave();
        _guest?.Session.Leave();
        _report.Finish();
    }

    public void Dispose()
    {
        _host?.Dispose();
        _guest?.Dispose();
        _room.Leave();
        _onInvite.Dispose();
    }

    private static void ShowStart()
    {
        Report.Say("  H   host, and invite a friend");
        Report.Say("  J   join a friend who hosts already");
        Report.Say("  Q   quit");
        Report.Say("To join by invite, leave this window open and accept the invite in Steam.\n");
    }

    private bool Do(string line)
    {
        if (line == "Q")
        {
            return false;
        }

        if (line == "L" && _guest != null)
        {
            _guest.Session.Leave();
        }
        else if (_host != null && !_host.IsJoined)
        {
            Invite(line);
        }
        else if (_host == null && _guest == null && !_room.IsEntering)
        {
            if (line == "H")
            {
                _host = new HostSide(_link, _report, _room.Has, _clock);
                _room.Create(() => _host != null, () => Report.Say(_room.Problem!));
            }
            else if (line == "J")
            {
                JoinWhoeverHosts();
            }
        }

        return true;
    }

    private void FollowRoom()
    {
        if (_room.IsOpen && !_wasOpen && _host != null)
        {
            _report.Check(true, "Steam opens a lobby for friends");
            ShowFriends();
        }

        if (_wasEntering && !_room.IsEntering && _room.Problem != null)
        {
            _report.Check(false, "The lobby lets a friend in");
            Report.Say(_room.Problem);
            ShowStart();
        }

        _wasOpen = _room.IsOpen;
        _wasEntering = _room.IsEntering;
    }

    private void ShowFriends()
    {
        _friends = Friends.Online();
        Report.Say(_friends.Count == 0 ? "\nNone of your friends is online." : "\nWho should get the invite? Type the number and press Enter.");
        for (var i = 0; i < _friends.Count; i++)
        {
            Report.Say($"  {i + 1,3}   {SteamFriends.GetFriendPersonaName(_friends[i])}");
        }

        Report.Say("    R   show the list again\n");
    }

    private void Invite(string line)
    {
        if (!_room.IsOpen || line == "R")
        {
            ShowFriends();
        }
        else if (int.TryParse(line, out var number) && number >= 1 && number <= _friends.Count)
        {
            var isSent = SteamMatchmaking.InviteUserToLobby(_room.Lobby, _friends[number - 1]);
            _report.Check(isSent, "Steam sends the invite");
            Report.Say("Your friend gets it in their Steam chat. They need this program open before they accept.");
        }
    }

    private void JoinWhoeverHosts()
    {
        var hosting = Friends.Hosting();
        if (hosting.Count == 0)
        {
            Report.Say("Steam does not show a friend who hosts. Ask for an invite instead.");
            return;
        }

        Report.Say($"Joining {SteamFriends.GetFriendPersonaName(hosting[0].Friend)}");
        Enter(hosting[0].Lobby);
    }

    private void Accept(CSteamID lobby)
    {
        if (_host != null || _guest != null)
        {
            Report.Say("You are already connected or hosting, so the invite was not used.");
            return;
        }

        _report.Check(true, "An accepted invite reaches the program");
        Enter(lobby);
    }

    private void Enter(CSteamID lobby) => _room.Enter(lobby, () => _guest == null, host =>
    {
        _guest = new GuestSide(_link, _report, host, _clock);
        _report.Check(true, _guestVisits++ == 0 ? "The lobby lets a friend in" : "The lobby lets a friend in again");
        Report.Say("Type L and press Enter to leave.");
    });

    /// <summary>Console.ReadLine would stop everything else until the player presses Enter.</summary>
    private string? ReadLine()
    {
        while (!Console.IsInputRedirected && Console.KeyAvailable)
        {
            var key = Console.ReadKey(true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                var line = _typed;
                _typed = "";
                return line;
            }

            if (key.Key == ConsoleKey.Backspace && _typed.Length > 0)
            {
                _typed = _typed.Substring(0, _typed.Length - 1);
                Console.Write("\b \b");
            }
            else if (!char.IsControl(key.KeyChar))
            {
                _typed += key.KeyChar;
                Console.Write(key.KeyChar);
            }
        }

        return null;
    }
}
