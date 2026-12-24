using System;
using System.Linq;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Session;

/// <summary>What this PC tells the other one about itself.</summary>
public sealed class PlayerIdentity
{
    public PlayerIdentity(string modVersion, string gameVersion, byte[] codeHash, byte[] contentHash, string playerName)
    {
        ModVersion = modVersion;
        GameVersion = gameVersion;
        CodeHash = codeHash;
        ContentHash = contentHash;
        PlayerName = DisplayText.Clean(playerName, DisplayText.MaxNameLength);
    }

    /// <summary>Only tests use another number than the real one.</summary>
    public int Protocol { get; set; } = MessageTypes.ProtocolVersion;

    public string ModVersion { get; set; }

    public string GameVersion { get; set; }

    public byte[] CodeHash { get; set; }

    public byte[] ContentHash { get; set; }

    public string PlayerName { get; }

    internal Hello ToHello(string password) =>
        new(Protocol, ModVersion, GameVersion, CodeHash, ContentHash, PlayerName, password);

    internal Reject ToReject(RejectReason reason) => new(reason, Protocol, ModVersion, GameVersion);

    /// <summary>Returns the first thing that does not match, or null when the two can play together.</summary>
    internal RejectReason? Compare(in Hello other)
    {
        if (other.Protocol != Protocol)
        {
            return RejectReason.WrongProtocol;
        }

        if (!string.Equals(other.ModVersion, ModVersion, StringComparison.Ordinal))
        {
            return RejectReason.WrongModVersion;
        }

        if (!string.Equals(other.GameVersion, GameVersion, StringComparison.Ordinal) || !other.CodeHash.SequenceEqual(CodeHash))
        {
            return RejectReason.DifferentGame;
        }

        return other.ContentHash.SequenceEqual(ContentHash) ? null : RejectReason.DifferentContent;
    }
}
