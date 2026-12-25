using System;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Sync;

/// <summary>
/// The client's idea of the host's clock. It goes on by itself between two messages, but never into a day that the host has
/// not reached, so the calendar never has to go back.
/// </summary>
public sealed class GuestClock
{
    /// <summary>Longer silence means that the host's game stands still, for example while it loads.</summary>
    private const double MaxGuess = 1;

    private Clock? _last;
    private double _receivedAt;
    private uint _requests;

    /// <summary>Null until the host has said something.</summary>
    public Clock? Last => _last;

    /// <summary>The host has answered every request, so what it says about pause and speed is what the client should show.</summary>
    public bool IsAnswered => _last is { } last && last.LastRequest >= _requests;

    /// <summary>For the next hospital. Requests go on counting, because the host still knows the old number.</summary>
    public void Forget() => _last = null;

    public void Receive(in Clock clock, double now)
    {
        _last = clock;
        _receivedAt = now;
    }

    /// <summary>What to send when the player presses a button.</summary>
    public ChangeSpeed Request(bool isPaused, byte speed) => new(++_requests, isPaused, speed);

    /// <summary>True while time passes in the hospital.</summary>
    public bool IsRunning(double now) => _last is { State: ClockState.Running } && now - _receivedAt < MaxGuess;

    /// <param name="now">On the same clock as in <see cref="Receive"/>.</param>
    /// <param name="scale">How fast the chosen speed is.</param>
    /// <param name="dayLength">Seconds in a day at normal speed.</param>
    /// <returns>The time of day in seconds, always inside the host's day.</returns>
    public float TimeOfDay(double now, float scale, float dayLength)
    {
        if (_last is not { } last)
        {
            return 0;
        }

        var passed = last.State == ClockState.Running ? Math.Min(Math.Max(now - _receivedAt, 0), MaxGuess) * scale : 0;
        return (float)Math.Min(last.TimeOfDay + passed, dayLength * 0.999);
    }
}
