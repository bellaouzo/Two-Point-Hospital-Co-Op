namespace TphCoop.Core.Messages;

/// <summary>The client has opened the hospital from the snapshot with this number.</summary>
public readonly struct Ready : IMessage
{
    public Ready(uint number) => Number = number;

    public uint Number { get; }

    public void Write(MessageWriter writer) => writer.VarUInt(Number);

    internal static Ready Read(MessageReader reader) => new(reader.VarUInt());
}
