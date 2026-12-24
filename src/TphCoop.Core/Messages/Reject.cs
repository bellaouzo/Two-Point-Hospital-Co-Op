namespace TphCoop.Core.Messages;

/// <summary>The numbers are sent, so they never change.</summary>
public enum RejectReason : byte
{
    WrongProtocol = 1,
    WrongModVersion = 2,
    DifferentGame = 3,
    DifferentContent = 4,
    WrongPassword = 5,
    SessionFull = 6,
    HostBusy = 7,
}

/// <summary>
/// The host does not let the client in. This message is the same in every protocol version, because it has to explain
/// that the versions are different. A reason that this version does not know is not an error.
/// </summary>
public readonly struct Reject : IMessage
{
    public Reject(RejectReason reason, int protocol, string modVersion, string gameVersion)
    {
        Reason = reason;
        Protocol = protocol;
        ModVersion = modVersion;
        GameVersion = gameVersion;
    }

    public RejectReason Reason { get; }

    public int Protocol { get; }

    public string ModVersion { get; }

    public string GameVersion { get; }

    public void Write(MessageWriter writer)
    {
        writer.Byte((byte)Reason);
        writer.Int32(Protocol);
        writer.Text(ModVersion, Hello.MaxVersionBytes);
        writer.Text(GameVersion, Hello.MaxVersionBytes);
    }

    internal static Reject Read(MessageReader reader) => new(
        (RejectReason)reader.Byte(), reader.Int32(), reader.Text(Hello.MaxVersionBytes), reader.Text(Hello.MaxVersionBytes));
}
