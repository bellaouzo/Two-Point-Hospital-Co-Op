using System;

namespace TphCoop.Launcher.Logic;

internal enum PlayMode
{
    Host,
    Join,

    /// <summary>The normal game, without the mod.</summary>
    Solo,

    /// <summary>The game was already open when the launcher opened.</summary>
    AlreadyOpen,
}

internal enum StartPhase
{
    /// <summary>Asked to start, but the game is not there yet. Steam may still be opening.</summary>
    Waiting,
    Loading,
    Open,

    /// <summary>It never appeared.</summary>
    DidNotOpen,

    /// <summary>It was open and is gone.</summary>
    Closed,
}

/// <summary>Follows a start of the game from what can be seen from outside.</summary>
internal sealed class StartWatcher(PlayMode mode, DateTime startedUtc, double usualSeconds, bool isBySteam = false)
{
    // Steam may have to open and update itself first.
    private static readonly TimeSpan s_patience = TimeSpan.FromMinutes(3);

    // A copy that Steam starts again is gone for a moment.
    private static readonly TimeSpan s_restartGap = TimeSpan.FromSeconds(12);

    // The mod writes its first lines within a few seconds.
    private static readonly TimeSpan s_switchTime = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan s_soloTime = TimeSpan.FromSeconds(8);

    private DateTime? _firstSeen;
    private DateTime _lastSeen;

    public PlayMode Mode { get; } = mode;

    /// <summary>The friends meet through a Steam invite and not by address.</summary>
    public bool IsBySteam { get; } = isBySteam;

    public DateTime StartedUtc { get; } = startedUtc;

    public StartPhase Phase { get; private set; } = StartPhase.Waiting;

    /// <summary>The game is open, but the mod did not start with it.</summary>
    public bool IsCoopMissing { get; private set; }

    /// <summary>The mod's own reason for staying off, or null.</summary>
    public string? OffReason { get; private set; }

    /// <summary>From 0 to 1. Only the end is certain, so the bar slows down and never gets there on its own.</summary>
    public double Progress(DateTime now)
    {
        var usual = usualSeconds is > 5 and < 300 ? usualSeconds : 35;
        return Phase == StartPhase.Open ? 1 : 1 - Math.Exp(-1.6 * Math.Max(0, (now - StartedUtc).TotalSeconds) / usual);
    }

    public void Update(DateTime now, bool isRunning, bool hasWindow, CoopLog log)
    {
        if (Phase is StartPhase.DidNotOpen or StartPhase.Closed)
        {
            return;
        }

        if (!isRunning)
        {
            if (_firstSeen == null)
            {
                Phase = now - StartedUtc > s_patience ? StartPhase.DidNotOpen : StartPhase.Waiting;
            }
            else if (Phase == StartPhase.Open || now - _lastSeen > s_restartGap)
            {
                Phase = StartPhase.Closed;
            }

            return;
        }

        _firstSeen ??= now;
        _lastSeen = now;
        if (Phase == StartPhase.Open && !IsCoopMissing)
        {
            OffReason = log.OffReason;
            return;
        }

        var openFor = now - _firstSeen.Value;
        OffReason = log.OffReason;
        IsCoopMissing = Mode is PlayMode.Host or PlayMode.Join && !log.IsCoopOn && openFor > s_switchTime;
        var isOpen = Mode switch
        {
            PlayMode.AlreadyOpen => true,
            PlayMode.Solo => hasWindow && openFor > s_soloTime,
            _ => log.HasMenu || log.OffReason != null || IsCoopMissing,
        };
        Phase = isOpen || Phase == StartPhase.Open ? StartPhase.Open : StartPhase.Loading;
    }
}
