namespace TphCoop.Core.Messages;

public enum ClockState : byte
{
    Running = 1,

    /// <summary>One of the players pressed pause, and either of them can end it.</summary>
    Paused = 2,

    /// <summary>The host reads a story message or looks at the career map. Only the host can go on.</summary>
    Held = 3,
}

/// <summary>The time in the host's hospital. Everything is in it, so a client that missed nothing else is right again.</summary>
public readonly struct Clock : IMessage
{
    /// <summary>The game has 7 speeds, and the players can reach the first three.</summary>
    public const int MaxSpeed = 6;

    public Clock(uint lastRequest, ClockState state, byte speed, uint day, float timeOfDay, GameClocks clocks)
    {
        LastRequest = lastRequest;
        State = state;
        Speed = speed;
        Day = day;
        TimeOfDay = timeOfDay;
        Clocks = clocks;
    }

    /// <summary>The newest <see cref="ChangeSpeed"/> that is already part of this.</summary>
    public uint LastRequest { get; }

    public ClockState State { get; }

    /// <summary>Which of the game's speeds is chosen, also while the clock stands.</summary>
    public byte Speed { get; }

    /// <summary>Days since the hospital opened.</summary>
    public uint Day { get; }

    /// <summary>Seconds since this day began, at normal speed.</summary>
    public float TimeOfDay { get; }

    public GameClocks Clocks { get; }

    public void Write(MessageWriter writer)
    {
        writer.VarUInt(LastRequest);
        writer.Byte((byte)State);
        writer.Byte(Speed);
        writer.VarUInt(Day);
        writer.Single(TimeOfDay);
        Clocks.Write(writer);
    }

    internal static Clock Read(MessageReader reader)
    {
        var clock = new Clock(
            reader.VarUInt(), (ClockState)reader.Byte(), reader.Byte(), reader.VarUInt(), reader.Single(), GameClocks.Read(reader));
        return clock.State is ClockState.Running or ClockState.Paused or ClockState.Held && clock.Speed <= MaxSpeed
            && clock.Day <= int.MaxValue && clock.TimeOfDay >= 0
            ? clock
            : throw new BadMessageException("This is no time in a hospital.");
    }
}
