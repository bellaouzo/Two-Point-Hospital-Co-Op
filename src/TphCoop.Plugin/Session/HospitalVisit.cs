using System;
using BepInEx.Logging;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Menu;
using TphCoop.Plugin.Mirror;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>
/// The guest's side: opens the host's hospital when its snapshot has arrived, and goes back to the main menu when the visit
/// is over. It outlives the session, because leaving a hospital takes a few seconds.
/// </summary>
internal sealed class HospitalVisit
{
    /// <summary>Less than the host waits, so that the guest can say what happened.</summary>
    private const double Timeout = 100;

    private readonly ManualLogSource _log = PluginLog.For("Visit");
    private readonly App _app;
    private readonly CoopSession _session;
    private readonly SnapshotReceiver _receiver;
    private Step _step;
    private string _levelId = "";
    private double _deadline;
    private bool _failed;

    public HospitalVisit(App app, CoopSession session)
    {
        _app = app;
        _session = session;
        _receiver = new SnapshotReceiver(session);
    }

    private enum Step
    {
        Waiting,
        OpeningCareer,
        OpeningHospital,
        Inside,
        Leaving,
    }

    public bool IsInside => CurrentStep == Step.Inside;

    private Step CurrentStep
    {
        get => _step;
        set
        {
            _log.LogDebug($"{_step} to {value}");
            _step = value;
        }
    }

    /// <summary>True when this player is in the main menu with their own career.</summary>
    public bool IsOver => CurrentStep == Step.Waiting;

    /// <summary>For the menu, while this player waits.</summary>
    public string Status => _receiver.Host switch
    {
        HospitalState.Closed => "Waiting for your friend to open a hospital.",
        HospitalState.Busy => "Your friend is in the middle of something. You come in right after that.",
        HospitalState.NotBaseGame => "Your friend's hospital uses DLC or custom items, so you cannot come in. They can open another one.",
        _ => $"Getting the hospital: {_receiver.Progress * 100:0}%",
    };

    private bool ShouldLeave => _failed || _session.State != SessionState.Joined || _receiver.Host != null;

    /// <summary>Call it once per frame, also after the session has ended.</summary>
    /// <returns>True when a visit has just ended and the main menu is back.</returns>
    public bool Update(double now)
    {
        switch (CurrentStep)
        {
            case Step.Waiting:
                if (_session.State == SessionState.Joined && _app.OpeningScreen.IsVisible && !CareerStart.IsBusy(_app)
                    && _receiver.Take() is { } snapshot)
                {
                    Open(snapshot, now);
                }

                break;
            case Step.OpeningCareer:
                OpenHospital(now);
                break;
            case Step.OpeningHospital:
                Arrive(now);
                break;
            case Step.Inside:
                StayInside();
                break;
            case Step.Leaving when _app.OpeningScreen.IsVisible && !App.IsQuitting && _app.Level == null:
                End();
                return true;
        }

        return false;
    }

    private void Open(Snapshot snapshot, double now)
    {
        _levelId = snapshot.LevelId;
        _failed = false;
        _deadline = now + Timeout;
        try
        {
            MirrorPatches.Install();
            VisitGuard.Begin(_app, snapshot);
            Entities.StartVisit();
            CurrentStep = Step.OpeningCareer;
            CareerStart.Open(_app, 0, isNew: false);
            _log.LogInfo($"Opening hospital {DisplayText.Clean(_levelId, SnapshotBegin.MaxIdBytes)}");
        }
        catch (Exception exception)
        {
            _log.LogError($"The snapshot could not be opened: {exception}");
            _session.StopJoining();
            End();
        }
    }

    private void OpenHospital(double now)
    {
        if (_app.MetagameMap?.StateMachine?.TopState is MetagameStatePlayer map && !_app.MetagameMap.IsTransitioning)
        {
            if (ShouldLeave)
            {
                Leave();
                return;
            }

            var level = _app.Metagame.LevelList.GetLevelConfigByID(_levelId);
            if (level == null)
            {
                Fail("The career has no such hospital.");
                return;
            }

            CurrentStep = Step.OpeningHospital;
            map.LaunchHospital(level);
        }
        else if (_app.OpeningScreen.IsVisible && !CareerStart.IsBusy(_app))
        {
            // The game goes back to the main menu by itself when it cannot read a career.
            _failed = true;
            CurrentStep = Step.Leaving;
            _log.LogError("The career could not be opened. The reason is in Player.log.");
            _session.StopJoining();
        }
        else if (now >= _deadline)
        {
            Fail("The career map took too long.");
        }
    }

    private void Arrive(double now)
    {
        var map = _app.MetagameMap;
        if (_app.IsLoading || map.IsTransitioning)
        {
            return;
        }

        if (_app.Level != null && !map.IsVisible)
        {
            CurrentStep = Step.Inside;
            if (!ShouldLeave)
            {
                _receiver.Ready();
                _log.LogInfo("Inside");
            }
        }
        else if (now >= _deadline || (map.IsVisible && map.StateMachine.TopState is MetagameStatePlayer))
        {
            Fail("The hospital could not be opened. The reason is in Player.log.");
        }
    }

    private void StayInside()
    {
        if (App.IsQuitting || _app.OpeningScreen.IsVisible)
        {
            // Through the game's own "Quit to Menu".
            CurrentStep = Step.Leaving;
            _session.Leave();
        }
        else if (ShouldLeave)
        {
            Leave();
        }
    }

    private void Fail(string reason)
    {
        _log.LogError(reason);
        _failed = true;
        _session.StopJoining();
        Leave();
    }

    private void Leave()
    {
        CurrentStep = Step.Leaving;
        _app.QuitToMenuDontSave();
    }

    private void End()
    {
        CurrentStep = Step.Waiting;
        VisitGuard.End(_app);
    }
}
