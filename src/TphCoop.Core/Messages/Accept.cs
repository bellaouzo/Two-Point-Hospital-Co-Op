namespace TphCoop.Core.Messages;

/// <summary>The host lets the client in.</summary>
public readonly struct Accept : IMessage
{
    public Accept(uint sessionId, string hostName)
    {
        SessionId = sessionId;
        HostName = hostName;
    }

    /// <summary>A random number that is the same on both sides, to match their logs.</summary>
    public uint SessionId { get; }

    public string HostName { get; }

    public void Write(MessageWriter writer)
    {
        writer.UInt32(SessionId);
        writer.Text(HostName, Hello.MaxNameBytes);
    }

    internal static Accept Read(MessageReader reader) => new(reader.UInt32(), reader.Text(Hello.MaxNameBytes));
}
