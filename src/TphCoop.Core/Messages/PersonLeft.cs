namespace TphCoop.Core.Messages;

/// <summary>A person is gone from the hospital.</summary>
public readonly struct PersonLeft : IMessage
{
    public PersonLeft(float time, int id)
    {
        Time = time;
        Id = id;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    public int Id { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.EntityId(Id);
    }

    internal static PersonLeft Read(MessageReader reader) => new(reader.Single(), reader.EntityId());
}
