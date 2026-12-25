namespace TphCoop.Core.Messages;

/// <summary>A bus, taxi or ambulance that brings people has come, does something else now, or is gone.</summary>
public readonly struct VehicleActed : IMessage
{
    public VehicleActed(float time, uint number, bool isGone, int definition, int stop, byte model, PersonActed.Actor? actor)
    {
        Time = time;
        Number = number;
        IsGone = isGone;
        Definition = definition;
        Stop = stop;
        Model = model;
        Actor = actor;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    /// <summary>Counts up from 0 since the client came in, beginning with the vehicles that were already there.</summary>
    public uint Number { get; }

    public bool IsGone { get; }

    public int Definition { get; }

    /// <summary>The game's number for the place where it stops.</summary>
    public int Stop { get; }

    /// <summary>Which of the models it is, because the game picks one at random.</summary>
    public byte Model { get; }

    public PersonActed.Actor? Actor { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.VarUInt(Number);
        writer.Bool(IsGone);
        writer.ContentId(Definition);
        writer.Int32(Stop);
        writer.Byte(Model);
        writer.Bool(Actor != null);
        Actor?.Write(writer);
    }

    internal static VehicleActed Read(MessageReader reader) => new(
        reader.Single(),
        reader.VarUInt(),
        reader.Bool(),
        reader.ContentId(),
        reader.Int32(),
        reader.Byte(),
        reader.Bool() ? PersonActed.Actor.Read(reader) : null);
}
