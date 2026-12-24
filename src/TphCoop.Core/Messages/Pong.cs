namespace TphCoop.Core.Messages;

/// <summary>The answer to a <see cref="Ping"/>, with the same number.</summary>
public readonly struct Pong : IMessage
{
    public Pong(uint sentAt) => SentAt = sentAt;

    public uint SentAt { get; }

    public void Write(MessageWriter writer) => writer.UInt32(SentAt);

    internal static Pong Read(MessageReader reader) => new(reader.UInt32());
}
