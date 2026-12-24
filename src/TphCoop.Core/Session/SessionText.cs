using TphCoop.Core.Messages;

namespace TphCoop.Core.Session;

/// <summary>What the players read when they cannot play together. Each side sees its own version first.</summary>
internal static class SessionText
{
    private const string VerifyFiles = "In Steam, verify the game files on both PCs, and remove other mods.";

    /// <summary>A refusal, for the player who hosts.</summary>
    public static string ForHost(RejectReason reason, PlayerIdentity me, in Hello friend) => reason switch
    {
        RejectReason.WrongPassword => "Someone tried to join with a wrong password.",
        RejectReason.HostBusy => "Your friend tried to join, but your game was busy. They can try again now.",
        _ => Mismatch(reason, me, friend.Protocol, friend.ModVersion, friend.GameVersion),
    };

    /// <summary>A refusal, for the player who wants to join.</summary>
    public static string ForClient(in Reject reject, PlayerIdentity me) => reject.Reason switch
    {
        RejectReason.WrongPassword => "The password is wrong. Ask your friend for the right one.",
        RejectReason.SessionFull => Full,
        RejectReason.HostBusy => "Your friend's game is busy. Try again in a moment.",
        _ => Mismatch(reject.Reason, me, reject.Protocol, reject.ModVersion, reject.GameVersion),
    };

    public const string Full = "Your friend is already playing with someone else. Only two can play together.";
    public const string Refused = "Something answered at that address, but it is not a co-op game.";
    public const string Unreachable = "Nobody answered. Check the address and port, and that your friend is hosting.";
    public const string NoGreeting = "The other side connected but did not say who it is.";
    public const string Lost = "The connection was lost.";
    public const string OtherLeft = "Your friend left.";
    public const string Left = "You left.";
    public const string BadData = "The connection was closed, because one side received damaged data.";

    public const string JoinStopped = "Joining the hospital did not finish. Your friend can try again.";
    public const string JoinStoppedClient = "Joining the hospital did not finish. You can try again.";

    private static string Mismatch(RejectReason reason, PlayerIdentity me, int protocol, string modVersion, string gameVersion)
    {
        // These come from the other PC.
        modVersion = DisplayText.Clean(modVersion, Hello.MaxVersionBytes, "an unknown version");
        gameVersion = DisplayText.Clean(gameVersion, Hello.MaxVersionBytes, "an unknown version");
        return reason switch
        {
            RejectReason.WrongProtocol =>
                $"Your versions of the co-op mod cannot talk to each other. You have {me.ModVersion} (protocol {me.Protocol}), " +
                $"your friend has {modVersion} (protocol {protocol}). Install the same version on both PCs.",
            RejectReason.WrongModVersion =>
                $"You need the same version of the co-op mod. You have {me.ModVersion}, your friend has {modVersion}.",
            RejectReason.DifferentGame when gameVersion != me.GameVersion =>
                $"You need the same version of the game. You have {me.GameVersion}, your friend has {gameVersion}.",
            RejectReason.DifferentGame => $"You both have game version {me.GameVersion}, but one game has changed files. {VerifyFiles}",
            RejectReason.DifferentContent => $"Your games have different content, although the versions match. {VerifyFiles}",
            _ => "Your friend's game refused the connection.",
        };
    }
}
