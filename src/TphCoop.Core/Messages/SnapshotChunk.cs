using System;

namespace TphCoop.Core.Messages;

/// <summary>The next piece of the snapshot.</summary>
public readonly struct SnapshotChunk : IMessage
{
    public const int MaxSize = 32 * 1024;

    public SnapshotChunk(ArraySegment<byte> data) => Data = data;

    /// <summary>Only valid while the message is handled.</summary>
    public ArraySegment<byte> Data { get; }

    public void Write(MessageWriter writer)
    {
        writer.Count(Data.Count, MaxSize);
        writer.Bytes(Data);
    }

    internal static SnapshotChunk Read(MessageReader reader) => new(reader.Bytes(reader.Count(MaxSize)));
}
