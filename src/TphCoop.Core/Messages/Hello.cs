using System;

namespace TphCoop.Core.Messages;

/// <summary>
/// The first message, from the client. The protocol and mod version always come first and never change, so that two
/// different versions can still tell the players what is wrong.
/// </summary>
public readonly struct Hello : IMessage
{
    public const int HashSize = 32;
    public const int MaxVersionBytes = 64;
    public const int MaxNameBytes = 128;
    public const int MaxPasswordBytes = 128;

    public Hello(
        int protocol, string modVersion, string gameVersion, byte[] codeHash, byte[] contentHash, string playerName, string password)
    {
        Protocol = protocol;
        ModVersion = modVersion;
        GameVersion = gameVersion;
        CodeHash = codeHash;
        ContentHash = contentHash;
        PlayerName = playerName;
        Password = password;
    }

    public int Protocol { get; }

    public string ModVersion { get; }

    public string GameVersion { get; }

    public byte[] CodeHash { get; }

    public byte[] ContentHash { get; }

    public string PlayerName { get; }

    /// <summary>Empty when none was entered.</summary>
    public string Password { get; }

    public void Write(MessageWriter writer)
    {
        writer.Int32(Protocol);
        writer.Text(ModVersion, MaxVersionBytes);
        writer.Text(GameVersion, MaxVersionBytes);
        WriteHash(writer, CodeHash);
        WriteHash(writer, ContentHash);
        writer.Text(PlayerName, MaxNameBytes);
        writer.Text(Password, MaxPasswordBytes);
    }

    internal static Hello Read(MessageReader reader)
    {
        var protocol = reader.Int32();
        var modVersion = reader.Text(MaxVersionBytes);
        if (protocol != MessageTypes.ProtocolVersion)
        {
            // The rest may look different in that version.
            reader.SkipRest();
            return new Hello(protocol, modVersion, "", Array.Empty<byte>(), Array.Empty<byte>(), "", "");
        }

        return new Hello(
            protocol,
            modVersion,
            reader.Text(MaxVersionBytes),
            ReadHash(reader),
            ReadHash(reader),
            reader.Text(MaxNameBytes),
            reader.Text(MaxPasswordBytes));
    }

    private static void WriteHash(MessageWriter writer, byte[] hash)
    {
        if (hash.Length != HashSize)
        {
            throw new ArgumentException($"A hash has {HashSize} bytes, not {hash.Length}.");
        }

        writer.Bytes(new ArraySegment<byte>(hash));
    }

    private static byte[] ReadHash(MessageReader reader)
    {
        var data = reader.Bytes(HashSize);
        var hash = new byte[HashSize];
        Buffer.BlockCopy(data.Array!, data.Offset, hash, 0, HashSize);
        return hash;
    }
}
