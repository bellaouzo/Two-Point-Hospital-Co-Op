using System;

namespace TphCoop.Core.Sync;

/// <summary>
/// The moment of the host's hospital that the client shows. It is a little in the past, so that the next position and the next
/// action are already there. Everything about people is played at this moment, so what they do fits to where they are.
/// Times are seconds of game time on the stage clock, which starts when the client comes in.
/// </summary>
/// <remarks>
/// A long way between the players does not matter, because everything is late by the same time. What matters is how
/// different the lateness is, so the playhead stays further behind when messages come irregularly.
/// </remarks>
public sealed class Playhead
{
    /// <summary>How long a late message is remembered, in real time. At most twice as long.</summary>
    private const float Memory = 5;

    /// <summary>Real time. Later than this counts as a stop and not as a slow connection.</summary>
    private const float MaxLateness = 1;

    /// <summary>Messages about places. One is always needed to go on, and the rest is for a frame that takes longer.</summary>
    private const float MinDelay = 2.5f;

    /// <summary>How much faster or slower than normal it may go to close a gap.</summary>
    private const float MaxCorrection = 0.1f;

    private readonly float _interval;
    private float _clock;
    private float _untilForget;
    private Lateness _recent = Lateness.None;
    private Lateness _before = Lateness.None;

    /// <param name="interval">Real time between two messages about places.</param>
    public Playhead(float interval) => _interval = interval;

    public float Now { get; private set; }

    /// <summary>How far it stays behind what has arrived, in real time.</summary>
    public float Delay { get; private set; }

    /// <summary>How often it had to jump, which means that the connection or a game stood still.</summary>
    public int Jumps { get; private set; }

    /// <summary>The host's clock stood at <paramref name="time"/> when it sent this.</summary>
    public void Receive(float time)
    {
        if (!_recent.IsKnown && !_before.IsKnown)
        {
            // From the start as far behind as it will be, so that it never has to slow down for that.
            Now = time - (_interval * MinDelay);
        }

        _recent = _recent.With(_clock - time);
    }

    /// <param name="passed">Game time since the last call. 0 while the hospital is paused.</param>
    /// <param name="speed">Game time per real time.</param>
    public void Advance(float passed, float speed)
    {
        if (passed <= 0 || speed <= 0 || (!_recent.IsKnown && !_before.IsKnown))
        {
            return;
        }

        _clock += passed;
        _untilForget -= passed / speed;
        var lateness = _recent.With(_before);
        if (_untilForget <= 0)
        {
            _untilForget = Memory;
            (_before, _recent) = (_recent.IsKnown ? _recent : _before, Lateness.None);
        }

        // The message with the shortest way says how late it is on the host.
        var spread = Math.Min(lateness.Most - lateness.Least, MaxLateness * speed);
        Delay = Math.Max(_interval * MinDelay, (_interval * 1.5f) + (spread / speed));
        var target = _clock - lateness.Least - (Delay * speed);
        var gap = target - (Now + passed);
        if (Math.Abs(gap) > (MaxLateness + Delay) * speed)
        {
            Jumps++;
            Now = Math.Max(Now, target);
            return;
        }

        var limit = passed * MaxCorrection;
        Now += passed + Math.Max(-limit, Math.Min(limit, gap * 0.1f));
    }

    private readonly struct Lateness
    {
        public static readonly Lateness None = new(float.MaxValue, float.MinValue);

        private Lateness(float least, float most)
        {
            Least = least;
            Most = most;
        }

        public float Least { get; }

        public float Most { get; }

        public bool IsKnown => Least <= Most;

        public Lateness With(float value) => new(Math.Min(Least, value), Math.Max(Most, value));

        public Lateness With(in Lateness other) => new(Math.Min(Least, other.Least), Math.Max(Most, other.Most));
    }
}
