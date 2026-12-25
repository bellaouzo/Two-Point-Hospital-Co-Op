using System;
using System.Collections.Generic;
using TH20;
using TphCoop.Core.Sync;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>
/// For the guest: everything that has to do with people waits here until the <see cref="Playhead"/> has reached it, so that
/// somebody sits down when they stand in front of the chair, and not while they still walk there.
/// </summary>
internal sealed class Stage
{
    private readonly Queue<(float Time, Action<Level> Do)> _waiting = new();
    private Playhead _playhead = new(PeopleSender.Interval);

    public float Now => _playhead.Now;

    public float Delay => _playhead.Delay;

    public int Jumps => _playhead.Jumps;

    /// <summary>False between two hospitals. Whatever is still on the way then is thrown away.</summary>
    public bool IsOpen { get; private set; }

    public void Restart(bool isOpen)
    {
        IsOpen = isOpen;
        _playhead = new Playhead(PeopleSender.Interval);
        _waiting.Clear();
    }

    /// <summary>The host's clock stood at <paramref name="time"/> when it sent something.</summary>
    public void Receive(float time) => _playhead.Receive(time);

    public void Wait(float time, Action<Level> action)
    {
        if (IsOpen)
        {
            Receive(time);
            _waiting.Enqueue((time, action));
        }
    }

    public void Update(Level level)
    {
        _playhead.Advance(Time.deltaTime, Time.timeScale);
        while (_waiting.Count > 0 && _waiting.Peek().Time <= _playhead.Now)
        {
            try
            {
                _waiting.Dequeue().Do(level);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(Stage), exception);
            }
        }
    }
}
