using System;

namespace TphCoop.Core.Messages;

/// <summary>The other side sent something that is not a valid message. The connection has to be closed.</summary>
public sealed class BadMessageException : Exception
{
    public BadMessageException(string message)
        : base(message)
    {
    }
}
