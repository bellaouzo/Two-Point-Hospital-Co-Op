using System;
using BepInEx.Logging;
using TH20;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Mirror;
using TphCoop.Plugin.People;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>Keeps the current session going, once per frame, and tells the player when it ends.</summary>
internal sealed class SessionRunner : MonoBehaviour
{
    private const double SpeedInterval = 10;

    private readonly ManualLogSource _log = PluginLog.For("Session");
    private App? _app;
    private HospitalSharing? _sharing;
    private HospitalVisit? _visit;
    private HospitalClock? _clock;
    private PeopleSync? _people;
    private string _roleBefore = "";
    private double _nextSpeedReport;
    private float _slowestFrame;
    private int _frames;

    /// <summary>Null when this player neither hosts nor joins.</summary>
    public CoopSession? Current { get; private set; }

    /// <summary>No session, and not on the way back from one either.</summary>
    public bool IsIdle => Current == null && _visit is not { IsOver: false };

    /// <summary>Why the last connection ended. Null while there was none since the session started.</summary>
    public SessionEnd? LastEnd { get; private set; }

    /// <summary>The co-op menu is open and shows by itself why a connection ended.</summary>
    public bool IsMenuOpen { get; set; }

    /// <summary>For test copies: nobody else can connect, and Windows does not ask about its firewall.</summary>
    public bool ThisPcOnly { get; set; }

    /// <summary>What the player in the co-op menu waits for. Empty for a host.</summary>
    public string VisitStatus => _visit?.Status ?? "";

    /// <summary>Both players are in the same hospital.</summary>
    public bool IsTogether => _visit?.IsInside ?? _sharing?.IsFriendInside ?? false;

    /// <summary>A visit has ended, and the menu should show how it goes on.</summary>
    public bool WantsMenu { get; set; }

    public static SessionRunner Prepare(GameObject host)
    {
        var runner = host.AddComponent<SessionRunner>();
        MainMenuPatch.Reached += app => runner._app = app;
        return runner;
    }

    public void Begin(CoopSession session)
    {
        if (_app == null)
        {
            throw new InvalidOperationException("The game has not finished starting.");
        }

        if (!IsIdle)
        {
            throw new InvalidOperationException("There already is a session.");
        }

        _roleBefore = PluginLog.Role;
        PluginLog.Role = session.IsHost ? "host" : "client";
        LastEnd = null;
        Current = session;
        _nextSpeedReport = 0;
        _sharing = session.IsHost ? new HospitalSharing(_app, session) : null;
        _visit = session.IsHost ? null : new HospitalVisit(_app, session);
        _clock = new HospitalClock(session);
        _people = new PeopleSync(session);
        session.Joined += OnJoined;
        session.Trouble += details => _log.LogWarning($"Bad data: {details}");
        session.Ended += OnEnded;
        _log.LogInfo(session.IsHost ? "Waiting for a player" : "Connecting");
    }

    private void Update()
    {
        var now = Time.realtimeSinceStartupAsDouble;
        UpdateVisit(now);
        UpdateContent();
        if (Current is not { } session)
        {
            return;
        }

        try
        {
            session.IsBusy = _app?.GameMode is GameModeSandbox;
            _sharing?.Update(now);
            session.Update(now);
            var shared = IsTogether && session.State == SessionState.Joined ? _app?.Level : null;
            _clock?.Update(shared, now);
            _people?.Enter(shared);
        }
        catch (Exception exception)
        {
            // A mistake in the mod must not repeat every frame or stop the game.
            _log.LogError($"The session failed: {exception}");
            session.Dispose();
            Notice.Read("Co-op stopped because of an error in the mod. Details are in coop.log.");
        }

        ReportSpeed(session, now);
        if (session.State == SessionState.Closed)
        {
            Current = null;
            _sharing?.Stop();
            _sharing = null;
            _clock?.Update(null, now);
            _clock = null;
            _people?.Enter(null);
            _people = null;
            Entities.Forget();
            _log.LogInfo("Session closed");
            PluginLog.Role = _roleBefore;
        }
    }

    /// <summary>Unity has moved the animations on by now.</summary>
    private void LateUpdate()
    {
        try
        {
            _people?.Send();
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(PeopleSync), exception);
        }
    }

    /// <summary>For the detailed log. A slow game explains many a connection problem.</summary>
    private void ReportSpeed(CoopSession session, double now)
    {
        if (!PluginLog.IsVerbose)
        {
            return;
        }

        _frames++;
        _slowestFrame = Math.Max(_slowestFrame, Time.unscaledDeltaTime);
        if (now < _nextSpeedReport)
        {
            return;
        }

        if (_nextSpeedReport > 0)
        {
            _log.LogDebug($"Round trip {session.RoundTrip?.ToString() ?? "unknown"} ms, {_frames / SpeedInterval:0} frames per second, slowest frame {_slowestFrame * 1000:0} ms");
            _log.LogDebug($"People: {_people?.TakeCost()}");
        }

        _nextSpeedReport = now + SpeedInterval;
        _frames = 0;
        _slowestFrame = 0;
    }

    /// <summary>Tells the friend that this game closes. Without it, they only notice after some seconds.</summary>
    private void OnApplicationQuit()
    {
        Current?.Dispose();
        VisitGuard.DeleteFolder();
    }

    private void OnDestroy() => Current?.Dispose();

    /// <summary>The game decides what is available while it loads, so nothing may change in the middle of that.</summary>
    private void UpdateContent()
    {
        if (_app == null || _app.IsLoading || App.IsQuitting)
        {
            return;
        }

        try
        {
            ContentFilter.Set(_app, !IsIdle);
        }
        catch (Exception exception)
        {
            _log.LogError($"The content filter failed: {exception}");
            Current?.Leave();
        }
    }

    private void UpdateVisit(double now)
    {
        try
        {
            if (_visit?.Update(now) == true)
            {
                WantsMenu = LastEnd?.Reason != EndReason.Left;
            }
        }
        catch (Exception exception)
        {
            _log.LogError($"The visit failed: {exception}");
            Current?.StopJoining();
            _visit = null;
            Notice.Read("Co-op stopped because of an error in the mod. Restart the game before you play on. Your saves are safe.");
        }
    }

    private void OnJoined()
    {
        _log.LogInfo($"Joined, session {Current!.SessionId:x8}");
        Notice.Withdraw();
        if (Current.IsHost && !IsMenuOpen)
        {
            Notice.Say($"{Current.FriendName} joined.");
        }
    }

    private void OnEnded(SessionEnd end)
    {
        LastEnd = end;
        _log.LogInfo($"Ended ({end.Reason}): {end.Message}");
        Notice.Release();
        if (end.Reason == EndReason.Left || IsMenuOpen)
        {
            return;
        }

        if (end.Reason == EndReason.OtherLeft)
        {
            Notice.Say(end.Message);
        }
        else
        {
            Notice.Read(end.Message);
        }
    }
}
