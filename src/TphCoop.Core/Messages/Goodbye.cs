namespace TphCoop.Core.Messages;

public enum GoodbyeReason : byte
{
    Left = 1,
    BadData = 2,

    /// <summary>The client could not be brought into the hospital.</summary>
    JoinStopped = 3,
}

/// <summary>This side is about to close the connection on purpose.</summary>
public readonly struct Goodbye : IMessage
{
    public Goodbye(GoodbyeReason reason) => Reason = reason;

    public GoodbyeReason Reason { get; }

    public void Write(MessageWriter writer) => writer.Byte((byte)Reason);

    internal static Goodbye Read(MessageReader reader)
    {
        var reason = (GoodbyeReason)reader.Byte();
        return reason is GoodbyeReason.Left or GoodbyeReason.BadData or GoodbyeReason.JoinStopped
            ? new Goodbye(reason)
            : throw new BadMessageException($"There is no goodbye reason {(byte)reason}.");
    }
}
