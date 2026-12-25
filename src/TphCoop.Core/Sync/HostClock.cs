using System;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Sync;

/// <summary>Decides when the host tells the client the time: at once when something changes, and otherwise regularly.</summary>
public sealed class HostClock
{
    private const double Interval = 0.25;

    private double _next;
    private (ClockState State, byte Speed, uint Day, uint Request) _sent;

    /// <summary>The newest request of the client that was carried out or turned down.</summary>
    public uint LastRequest { get; private set; }

    /// <summary>For a client that has just come in.</summary>
    public void Restart() => _next = 0;

    /// <returns>True when this request is new. A client counts up, so an old number was already answered.</returns>
    public bool Accept(ChangeSpeed change)
    {
        if (change.Number <= LastRequest)
        {
            return false;
        }

        LastRequest = change.Number;
        return true;
    }

    /// <summary>Call it once per frame. True when <paramref name="clock"/> should be sent now.</summary>
    public bool IsDue(in Clock clock, double now)
    {
        var state = (clock.State, clock.Speed, clock.Day, clock.LastRequest);
        if (now < _next && state == _sent)
        {
            return false;
        }

        _sent = state;
        _next = now + Interval;
        return true;
    }
}
