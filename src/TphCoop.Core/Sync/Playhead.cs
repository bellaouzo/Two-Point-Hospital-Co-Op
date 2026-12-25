using System;

namespace TphCoop.Core.Sync;

/// <summary>
/// The moment of the host's hospital that the client shows. It is a little in the past, so that the next position and the next
/// action are already there. Everything about people is played at this moment, so what they do fits to where they are.
/// Times are seconds of game time on the stage clock, which starts when the client comes in.
/// </summary>
public sealed class Playhead
{
    /// <summary>More than this cannot be caught up without being seen.</summary>
    private const float MaxGap = 1.5f;

    /// <summary>How much faster or slower than normal it may go to close a gap.</summary>
    private const float MaxCorrection = 0.1f;

    private float _newest;
    private float _sinceNewest;
    private bool _started;

    public float Now { get; private set; }

    /// <summary>How often it had to jump. More than the first time means that the connection or a game stood still.</summary>
    public int Jumps { get; private set; }

    /// <summary>The host's clock stood at <paramref name="time"/> when it sent this.</summary>
    public void Receive(float time)
    {
        if (!_started)
        {
            _started = true;
            _newest = time;
            Now = time;
        }
        else if (time > _newest)
        {
            _newest = time;
            _sinceNewest = 0;
        }
    }

    /// <param name="passed">Game time since the last call. 0 while the hospital is paused.</param>
    /// <param name="delay">How far to stay behind the host, in game time.</param>
    public void Advance(float passed, float delay)
    {
        if (!_started || passed <= 0)
        {
            return;
        }

        // Between two messages the host's clock goes on, but only for as long as messages usually take.
        _sinceNewest += passed;
        var target = _newest + Math.Min(_sinceNewest, delay) - delay;
        var gap = target - (Now + passed);
        if (Math.Abs(gap) > Math.Max(MaxGap, delay * 3))
        {
            Jumps++;
            Now = Math.Max(Now, target);
            return;
        }

        var limit = passed * MaxCorrection;
        Now += passed + Math.Max(-limit, Math.Min(limit, gap * 0.1f));
    }
}
