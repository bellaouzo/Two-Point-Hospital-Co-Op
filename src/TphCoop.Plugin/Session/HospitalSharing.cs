using System;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>
/// The host's side of a friend coming in: waits for a good moment, stops the clock, sends the hospital and goes on when the
/// friend has opened it. The game's loading screen covers everything meanwhile, so nothing can change.
/// </summary>
internal sealed class HospitalSharing
{
    private readonly ManualLogSource _log = PluginLog.For("Sharing");
    private readonly App _app;
    private readonly CoopSession _session;
    private readonly SnapshotSender _sender;
    private readonly GameObject _notices;
    private Level? _level;
    private bool _isCovered;
    private bool _uncover;
    private bool _toldHost;
    private string? _problem;
    private double _nextCheck;
    private double _nextReason;
    private VisitState _stateBefore;
    private bool _inputBefore;

    public HospitalSharing(App app, CoopSession session, GameObject notices)
    {
        _app = app;
        _session = session;
        _notices = notices;
        _sender = new SnapshotSender(session);
    }

    /// <summary>The friend is in the same hospital.</summary>
    public bool IsFriendInside => _sender.State == VisitState.Inside;

    /// <summary>Call it once per frame, before the session's own update.</summary>
    public void Update(double now)
    {
        Uncover();
        if (_session.State != SessionState.Joined)
        {
            Release();
            return;
        }

        if (!IsOpen() || (_level != null && _level != _app.Level))
        {
            Release();
            _level = null;
            _problem = null;
            _nextCheck = 0;
            _sender.Tell(HospitalState.Closed);
            return;
        }

        if (_isCovered && Input.GetKeyDown(KeyCode.Escape))
        {
            _log.LogInfo("The host does not want to wait");
            _session.StopJoining();
            return;
        }

        switch (_sender.State)
        {
            case VisitState.Outside when !_isCovered:
                Prepare(now);
                break;
            case VisitState.Outside when !_app.LoadSaveProgressScreen.IsAnimating:
                Send();
                break;
            case VisitState.Sending:
                _app.LoadSaveProgressScreen.SetProgress(_sender.Progress);
                break;
            case VisitState.Opening:
                Describe("Your friend's game is opening the hospital.");
                _app.LoadSaveProgressScreen.SetProgress(1);
                break;
            case VisitState.Inside when _isCovered:
                _log.LogInfo("The friend is in the hospital");
                Release();
                break;
        }

        _sender.Update(now);
        if (_sender.State != _stateBefore)
        {
            _log.LogDebug($"The friend: {_stateBefore} to {_sender.State}");
            _stateBefore = _sender.State;
        }
    }

    /// <summary>For the end of the session.</summary>
    public void Stop()
    {
        Release();
        Uncover();
    }

    private bool IsOpen() =>
        _app.Level != null && !_app.IsLoading && !App.IsQuitting && _app.GameMode is GameModeCareer && !_app.Level.FinanceManager.IsBankrupt;

    private void Prepare(double now)
    {
        if (!IsSuitable(now))
        {
            return;
        }

        var map = _app.MetagameMap;
        if (_uncover || !SnapshotCapture.IsGoodMoment(_app) || _app.Level.GameTime.IsSuperPaused
            || map.IsVisible || map.IsTransitioning || _app.LoadSaveProgressScreen.IsVisible || _app.MessageBox.IsVisibleOrClosing)
        {
            if (_nextReason <= now)
            {
                _nextReason = now + 5;
                _log.LogDebug($"Not a good moment: menu {_app.MessageBox.IsVisibleOrClosing}, map {map.IsVisible}, paused by the game {_app.Level.GameTime.IsSuperPaused}");
            }

            _sender.Tell(HospitalState.Busy);
            if (!_toldHost && !_app.LoadSaveProgressScreen.IsVisible)
            {
                _toldHost = true;
                PlayerNotice.Show(_notices, "Your friend is waiting to come in. Finish what you are building, carrying or reading first.");
            }

            return;
        }

        _toldHost = false;
        PlayerNotice.Hide(_notices);
        _level = _app.Level;
        _isCovered = true;
        TimeFreeze.Start(_level);
        _inputBefore = _app.InputManager.Enabled;
        _app.InputManager.Enabled = false;
        _app.LoadSaveProgressScreen.Show(_level.Config);
        Describe("Sending the hospital.");
    }

    /// <summary>Only the base game is shared. The host may still change the hospital, so this is looked at again.</summary>
    private bool IsSuitable(double now)
    {
        if (now >= _nextCheck)
        {
            _nextCheck = now + 1;
            var problem = ContentFilter.FindProblem(_app);
            if (problem != null && problem != _problem)
            {
                _log.LogInfo($"Not shared, because it uses: {problem}");
                PlayerNotice.Show(
                    _notices, $"Your friend cannot come into this hospital. Co-op works with the base game only, and this hospital uses: {problem}.");
            }

            _problem = problem;
        }

        if (_problem != null)
        {
            _sender.Tell(HospitalState.NotBaseGame);
        }

        return _problem == null;
    }

    private void Send()
    {
        try
        {
            _sender.Send(SnapshotCapture.Take(_app));
        }
        catch (InvalidOperationException exception)
        {
            _log.LogError($"No snapshot: {exception.Message}");
            _session.StopJoining();
        }
    }

    private void Describe(string text)
    {
        var data = AccessTools.Field(typeof(LoadSaveProgressScreen), "_currentLoadSaveScreenData").GetValue(_app.LoadSaveProgressScreen);
        if (data is LoadSaveProgressData screen && screen.TitleLabelText != null)
        {
            screen.TitleLabelText.text = "Your friend is joining";
            screen.DetailsLabelText.text = $"{text} Press Esc to play on without them.";
        }
    }

    /// <summary>Lets the host play on.</summary>
    private void Release()
    {
        if (!_isCovered)
        {
            return;
        }

        _isCovered = false;
        _uncover = true;
        TimeFreeze.Stop(_level == _app.Level ? _level : null);
        _app.InputManager.Enabled = _inputBefore;
        Uncover();
    }

    /// <summary>The loading screen cannot be hidden while it is still coming in.</summary>
    private void Uncover()
    {
        if (_uncover && !_app.LoadSaveProgressScreen.IsAnimating)
        {
            _uncover = false;
            _app.LoadSaveProgressScreen.Hide();
        }
    }
}
