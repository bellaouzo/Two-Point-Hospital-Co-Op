using System;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Core.Sync;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Mirror;

/// <summary>
/// One clock for both players. It runs on the host, and either player can pause it or change its speed. While they are
/// together, a menu does not stop it. A story message or the career map on the host does.
/// </summary>
internal sealed class HospitalClock
{
    private const double NewsDelay = 1.5;
    private const float MaxDrift = 0.25f;

    private static readonly AccessTools.FieldRef<GameTime, float> s_time = AccessTools.FieldRefAccess<GameTime, float>("_time");
    private static readonly AccessTools.FieldRef<GameTime, float> s_unscaled = AccessTools.FieldRefAccess<GameTime, float>("_unscaledTime");
    private static readonly AccessTools.FieldRef<TimelineManager, float> s_timeOfDay = AccessTools.FieldRefAccess<TimelineManager, float>("_elapsedTime");
    private static readonly Action<GameTime, double> s_setPaused = Setter(nameof(GameTime.PausedDuration));
    private static readonly Action<GameTime, double> s_setHeld = Setter(nameof(GameTime.SuperPausedDuration));

    private readonly ManualLogSource _log = PluginLog.For("Clock");
    private readonly CoopSession _session;
    private readonly HostClock _host = new();
    private readonly GuestClock _guest = new();
    private Level? _level;
    private double _now;
    private double _heldSince;
    private bool _toldGuest;
    private bool _shownPaused;
    private int _shownSpeed;
    private float[] _scales = Array.Empty<float>();

    public HospitalClock(CoopSession session)
    {
        _session = session;
        if (session.IsHost)
        {
            session.Link.On(MessageTypes.ChangeSpeed, OnChangeSpeed);
        }
        else
        {
            session.Link.On(MessageTypes.Clock, OnClock);
        }
    }

    /// <summary>Null while the players are not in the same hospital.</summary>
    public static HospitalClock? Current { get; private set; }

    /// <param name="level">The hospital that both players are in, or null.</param>
    public void Update(Level? level, double now)
    {
        _now = now;
        if (level != _level)
        {
            Switch(level);
        }

        if (_level == null)
        {
            return;
        }

        if (_session.IsHost)
        {
            var clock = Read(_level);
            if (_host.IsDue(clock, now))
            {
                _session.Link.Send(MessageTypes.Clock, clock);
            }
        }
        else
        {
            SendWish(_level.GameTime);
            TellGuest();
            if (FindScale(_level.GameTime) is { } scale && !Mathf.Approximately(scale, Time.timeScale))
            {
                Refresh(_level.GameTime);
            }
        }
    }

    /// <summary>How fast time passes, or null when the game decides that itself.</summary>
    public float? FindScale(GameTime time)
    {
        if (time != _level?.GameTime)
        {
            return null;
        }

        var isRunning = _session.IsHost ? !time.IsSuperPaused && !time.IsPausedByUser : _guest.IsRunning(_now);
        return isRunning ? ScaleOf(time) : 0;
    }

    /// <summary>For a guest: the host's date, or null when it is not known yet.</summary>
    public (int Day, float TimeOfDay)? FindDate() => _level != null && _guest.Last is { } last
        ? ((int)last.Day, _guest.TimeOfDay(_now, ScaleOf(_level.GameTime), GameAlgorithms.Config.SecondsPerDay))
        : null;

    private static Action<GameTime, double> Setter(string property) =>
        AccessTools.MethodDelegate<Action<GameTime, double>>(AccessTools.PropertySetter(typeof(GameTime), property));

    /// <summary>Lets the game work out its speed again.</summary>
    private static void Refresh(GameTime time) => time.IsSuperPaused = time.IsSuperPaused;

    private static bool IsAllowed(GameTime time, int speed) => speed <= time.ReleaseMaxTimeScaleIndex;

    /// <summary>A guest's buttons can already show a wish that the host has not answered.</summary>
    private float ScaleOf(GameTime time)
    {
        var speed = _session.IsHost ? time.TimeScaleIndex : _guest.Last?.Speed ?? 0;
        return speed < _scales.Length ? _scales[speed] : 1;
    }

    private void Switch(Level? level)
    {
        var before = _level;
        _level = level;
        Current = level == null ? null : this;
        _guest.Forget();
        _host.Restart();
        ReleaseNews();
        if (level != null)
        {
            _scales = (float[])AccessTools.PropertyGetter(typeof(GameTime), "TimeScales").Invoke(level.GameTime, null);
            _shownPaused = level.GameTime.IsPausedByUser;
            _shownSpeed = level.GameTime.TimeScaleIndex;
            Refresh(level.GameTime);
        }
        else if (_session.IsHost && before != null)
        {
            // A menu that is open now pauses again, as it does without a friend.
            Refresh(before.GameTime);
        }
    }

    private Clock Read(Level level)
    {
        var time = level.GameTime;
        var state = time.IsSuperPaused ? ClockState.Held : time.IsPausedByUser ? ClockState.Paused : ClockState.Running;
        var clocks = new GameClocks(s_time(time), s_unscaled(time), time.CurrentGameTime, time.PausedDuration, time.SuperPausedDuration);
        return new Clock(
            _host.LastRequest, state, (byte)time.TimeScaleIndex, (uint)level.TimelineManager.TotalGameDaysPassed, s_timeOfDay(level.TimelineManager), clocks);
    }

    /// <summary>The guest pressed a button. The answer is the next clock, also when nothing could be changed.</summary>
    private void OnChangeSpeed(ChangeSpeed change)
    {
        if (!_host.Accept(change) || _level == null || !IsAllowed(_level.GameTime, change.Speed))
        {
            return;
        }

        var time = _level.GameTime;
        _log.LogDebug($"The guest wants speed {change.Speed}, {(change.IsPaused ? "paused" : "running")}");
        if (time.IsPausedByUser != change.IsPaused)
        {
            time.IsPausedByUser = change.IsPaused;
        }

        time.TimeScaleIndex = change.Speed;
    }

    private void OnClock(Clock clock)
    {
        if (_level == null)
        {
            // On the way out.
            return;
        }

        _guest.Receive(clock, _now);
        var time = _level.GameTime;
        Correct(ref s_time(time), clock.Clocks.Time, clock.State);
        Correct(ref s_unscaled(time), clock.Clocks.Unscaled, clock.State);
        time.CurrentGameTime = clock.Clocks.InGame;
        s_setPaused(time, clock.Clocks.Paused);
        s_setHeld(time, clock.Clocks.Held);
        if (_guest.IsAnswered)
        {
            Show(time, clock);
        }
    }

    /// <summary>Animations use these, so a small difference is closed step by step while they run.</summary>
    private static void Correct(ref float mine, float hosts, ClockState state)
    {
        var drift = hosts - mine;
        mine = state != ClockState.Running || Math.Abs(drift) > MaxDrift ? hosts : mine + (drift * 0.2f);
    }

    private void Show(GameTime time, in Clock clock)
    {
        // The host does not say whether the players had paused before a story message came.
        _shownPaused = clock.State == ClockState.Held ? time.IsPausedByUser : clock.State == ClockState.Paused;
        _shownSpeed = clock.Speed;
        if (time.IsPausedByUser != _shownPaused)
        {
            time.IsPausedByUser = _shownPaused;
        }

        time.TimeScaleIndex = _shownSpeed;
    }

    /// <summary>
    /// The buttons and keys change the guest's own values, and nothing else looks at those. So whatever the player pressed,
    /// the difference is what they want.
    /// </summary>
    private void SendWish(GameTime time)
    {
        if (time.IsPausedByUser == _shownPaused && time.TimeScaleIndex == _shownSpeed)
        {
            return;
        }

        _shownPaused = time.IsPausedByUser;
        _shownSpeed = time.TimeScaleIndex;
        _session.Link.Send(MessageTypes.ChangeSpeed, _guest.Request(_shownPaused, (byte)_shownSpeed));
    }

    private void TellGuest()
    {
        if (_guest.Last is not { State: ClockState.Held })
        {
            ReleaseNews();
        }
        else if (_heldSince == 0)
        {
            _heldSince = _now;
        }
        else if (!_toldGuest && _now - _heldSince > NewsDelay)
        {
            _toldGuest = true;
            Notice.Hold("Time stands still while your friend reads a message or looks at the career map.");
        }
    }

    private void ReleaseNews()
    {
        _heldSince = 0;
        if (_toldGuest)
        {
            _toldGuest = false;
            Notice.Release();
        }
    }
}
