using System.Collections.Generic;

namespace TphCoop.Core.Messages;

/// <summary>How somebody got to a place.</summary>
public enum StepKind : byte
{
    /// <summary>In a straight line from the place before, even if a message in between got lost.</summary>
    Walk = 0,

    /// <summary>They stood still until the time of the message before this one.</summary>
    Start = 1,

    /// <summary>They are suddenly there.</summary>
    Jump = 2,
}

/// <summary>Where people are who moved a moment ago. The next one replaces it, so it may be lost.</summary>
public readonly struct PeopleMoved : IMessage
{
    /// <summary>How many fit into one message on the movement channel.</summary>
    public const int MaxCount = 60;

    private const byte OnGround = 4;

    public PeopleMoved(float time, float previous, IReadOnlyList<Step> steps)
    {
        Time = time;
        Previous = previous;
        Steps = steps;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    /// <summary>When the host looked the last time.</summary>
    public float Previous { get; }

    public IReadOnlyList<Step> Steps { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.Single(Previous);
        writer.Count(Steps.Count, MaxCount);
        for (var i = 0; i < Steps.Count; i++)
        {
            writer.EntityId(Steps[i].Id);
            var isOnGround = Steps[i].Place.IsOnGround;
            writer.Byte((byte)((byte)Steps[i].Way | (isOnGround ? OnGround : 0)));
            Steps[i].Place.Write(writer, withHeight: !isOnGround);
        }
    }

    internal static PeopleMoved Read(MessageReader reader)
    {
        var (time, previous) = (reader.Single(), reader.Single());
        var steps = new Step[reader.Count(MaxCount)];
        for (var i = 0; i < steps.Length; i++)
        {
            var id = reader.EntityId();
            var kind = reader.Byte();
            var way = (StepKind)(kind & ~OnGround);
            steps[i] = way <= StepKind.Jump
                ? new Step(id, way, Place.Read(reader, withHeight: (kind & OnGround) == 0))
                : throw new BadMessageException($"There is no kind of step {kind}.");
        }

        return new PeopleMoved(time, previous, steps);
    }

    public readonly struct Step
    {
        public Step(int id, StepKind way, Place place)
        {
            Id = id;
            Way = way;
            Place = place;
        }

        public int Id { get; }

        public StepKind Way { get; }

        public Place Place { get; }
    }
}
