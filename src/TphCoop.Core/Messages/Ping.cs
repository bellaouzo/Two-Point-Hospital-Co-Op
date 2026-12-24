namespace TphCoop.Core.Messages;

/// <summary>Asks for an answer, to measure the delay.</summary>
public readonly struct Ping : IMessage
{
    public Ping(uint sentAt) => SentAt = sentAt;

    /// <summary>Milliseconds on the sender's own clock.</summary>
    public uint SentAt { get; }

    public void Write(MessageWriter writer) => writer.UInt32(SentAt);

    internal static Ping Read(MessageReader reader) => new(reader.UInt32());
}
