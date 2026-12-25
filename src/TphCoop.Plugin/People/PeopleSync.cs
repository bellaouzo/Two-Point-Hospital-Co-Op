using System.Diagnostics;
using TH20;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>People do the same thing on both sides. The host sends what they do, and the guest plays it a moment later.</summary>
internal sealed class PeopleSync
{
    private readonly PeopleSender? _peopleSender;
    private readonly VehicleSender? _vehicleSender;
    private readonly Stage? _stage;
    private readonly PeopleReceiver? _peopleReceiver;
    private readonly VehicleReceiver? _vehicleReceiver;
    private readonly Stopwatch _work = new();
    private Level? _level;
    private int _frames;

    public PeopleSync(CoopSession session)
    {
        if (session.IsHost)
        {
            _peopleSender = new PeopleSender(session.Link);
            _vehicleSender = new VehicleSender(session.Link);
        }
        else
        {
            _stage = new Stage();
            _peopleReceiver = new PeopleReceiver(session.Link, _stage);
            _vehicleReceiver = new VehicleReceiver(session.Link, _stage);
        }
    }

    /// <summary>Null while the players are not in the same hospital.</summary>
    public static PeopleSync? Current { get; private set; }

    /// <summary>The moment that this side shows. The same number means the same moment on both.</summary>
    public float Now => _peopleSender?.Now ?? _stage?.Now ?? 0;

    /// <summary>For the log.</summary>
    public string Status => _stage == null
        ? "sending"
        : $"{_stage.Delay * 1000:0} ms behind, {_stage.Jumps} jumps, put right {_peopleReceiver!.Corrections} times";

    /// <param name="level">The hospital that both players are in, or null.</param>
    public void Enter(Level? level)
    {
        if (_level == level)
        {
            return;
        }

        _level = level;
        Current = level == null ? null : this;
        _peopleSender?.Restart();
        _vehicleSender?.Restart();
        _stage?.Restart(isOpen: level != null);
        _peopleReceiver?.Restart();
        _vehicleReceiver?.Restart(level);
    }

    /// <summary>For the host, once per frame after the animations.</summary>
    public void Send()
    {
        if (_level == null || _peopleSender == null || _vehicleSender == null)
        {
            return;
        }

        _work.Start();
        _peopleSender.Update(_level);
        _vehicleSender.Update(_level, _peopleSender.Now);
        _work.Stop();
        _frames++;
    }

    /// <summary>For the guest, once per frame after the animations.</summary>
    public void Place()
    {
        if (_level != null)
        {
            _work.Start();
            _peopleReceiver?.Place(_level);
            _work.Stop();
        }
    }

    /// <summary>For the guest, in the place where the game would update its people.</summary>
    public void Play(Level level)
    {
        if (_level != level || _stage == null)
        {
            return;
        }

        _work.Start();
        _stage.Update(level);
        _peopleReceiver!.Update(level, Time.deltaTime);
        _vehicleReceiver!.Update(Time.deltaTime);
        _work.Stop();
        _frames++;
    }

    /// <summary>For the detailed log: how long this takes in a frame, since the last call.</summary>
    public string TakeCost()
    {
        var text = $"{_work.Elapsed.TotalMilliseconds / Mathf.Max(_frames, 1):0.00} ms per frame for {_level?.CharacterManager.AllCharacters.Count ?? 0} people, {Status}";
        _work.Reset();
        _frames = 0;
        return text;
    }
}
