namespace TphCoop.Core.Messages;

/// <summary>How much of a snapshot has arrived. The host sends more only after this.</summary>
public readonly struct SnapshotProgress : IMessage
{
    public SnapshotProgress(uint number, uint received)
    {
        Number = number;
        Received = received;
    }

    public uint Number { get; }

    /// <summary>In bytes, from the start.</summary>
    public uint Received { get; }

    public void Write(MessageWriter writer)
    {
        writer.VarUInt(Number);
        writer.VarUInt(Received);
    }

    internal static SnapshotProgress Read(MessageReader reader) => new(reader.VarUInt(), reader.VarUInt());
}
