namespace TphCoop.Core.Messages;

/// <summary>The client pressed pause or another speed. The host answers with <see cref="Clock.LastRequest"/>.</summary>
public readonly struct ChangeSpeed : IMessage
{
    public ChangeSpeed(uint number, bool isPaused, byte speed)
    {
        Number = number;
        IsPaused = isPaused;
        Speed = speed;
    }

    /// <summary>Counts up from 1.</summary>
    public uint Number { get; }

    public bool IsPaused { get; }

    public byte Speed { get; }

    public void Write(MessageWriter writer)
    {
        writer.VarUInt(Number);
        writer.Bool(IsPaused);
        writer.Byte(Speed);
    }

    internal static ChangeSpeed Read(MessageReader reader)
    {
        var change = new ChangeSpeed(reader.VarUInt(), reader.Bool(), reader.Byte());
        return change.Speed <= Clock.MaxSpeed ? change : throw new BadMessageException($"There is no speed {change.Speed}.");
    }
}
