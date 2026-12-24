namespace TphCoop.Core.Session;

public enum EndReason
{
    /// <summary>The handshake found something that does not match.</summary>
    Refused,

    /// <summary>This player left.</summary>
    Left,

    /// <summary>The other player left.</summary>
    OtherLeft,

    /// <summary>The connection broke.</summary>
    Lost,

    /// <summary>There was no answer.</summary>
    NoAnswer,

    /// <summary>One side received something that is not a valid message.</summary>
    BadData,

    /// <summary>The client could not be brought into the hospital, or the host did not want to wait for it.</summary>
    JoinStopped,
}

/// <summary>Why a connection ended, with the text to show to this player.</summary>
public sealed class SessionEnd
{
    public SessionEnd(EndReason reason, string message)
    {
        Reason = reason;
        Message = message;
    }

    public EndReason Reason { get; }

    /// <summary>Holds no names, addresses or passwords, so it can also go into the log.</summary>
    public string Message { get; }
}
