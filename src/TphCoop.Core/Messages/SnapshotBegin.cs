using System;
using System.Linq;

namespace TphCoop.Core.Messages;

/// <summary>A snapshot follows. It replaces one that is still on its way.</summary>
public readonly struct SnapshotBegin : IMessage
{
    public const int HashSize = 32;
    public const int MaxIdBytes = 64;

    /// <summary>Far above any real hospital: a busy one is 1 MB. It limits what a damaged number can do.</summary>
    public const int MaxPartSize = 64 * 1024 * 1024;

    public SnapshotBegin(uint number, string levelId, int careerSize, int levelSize, byte[] hash)
    {
        Number = number;
        LevelId = levelId;
        CareerSize = careerSize;
        LevelSize = levelSize;
        Hash = hash;
    }

    /// <summary>Counts up, so that late answers to an older snapshot are recognized.</summary>
    public uint Number { get; }

    public string LevelId { get; }

    public int CareerSize { get; }

    public int LevelSize { get; }

    /// <summary>SHA-256 of the career followed by the hospital.</summary>
    public byte[] Hash { get; }

    public void Write(MessageWriter writer)
    {
        writer.VarUInt(Number);
        writer.Text(LevelId, MaxIdBytes);
        writer.Count(CareerSize, MaxPartSize);
        writer.Count(LevelSize, MaxPartSize);
        writer.Bytes(new ArraySegment<byte>(Hash, 0, HashSize));
    }

    internal static SnapshotBegin Read(MessageReader reader)
    {
        var begin = new SnapshotBegin(
            reader.VarUInt(), reader.Text(MaxIdBytes), reader.Count(MaxPartSize), reader.Count(MaxPartSize), reader.Bytes(HashSize).ToArray());
        return begin.CareerSize > 0 && begin.LevelSize > 0 ? begin : throw new BadMessageException("A snapshot is empty.");
    }
}
