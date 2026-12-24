using System;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Messages;

public interface IMessage
{
    void Write(MessageWriter writer);
}

public enum Sender
{
    Host,
    Client,
    Both,
}

/// <summary>What both sides have to know about one kind of message.</summary>
public abstract class MessageType
{
    private protected MessageType(byte id, string name, Sender sender, Channel channel)
    {
        Id = id;
        Name = name;
        Sender = sender;
        Channel = channel;
    }

    /// <summary>The first byte of the message. A number is never used again for something else.</summary>
    public byte Id { get; }

    public string Name { get; }

    public Sender Sender { get; }

    public Channel Channel { get; }

    public override string ToString() => $"{Name} ({Id})";
}

public sealed class MessageType<T> : MessageType
    where T : struct, IMessage
{
    internal MessageType(byte id, Sender sender, Channel channel, Func<MessageReader, T> read)
        : base(id, typeof(T).Name, sender, channel)
    {
        Read = read;
    }

    public Func<MessageReader, T> Read { get; }
}
