using System.Collections.Generic;

namespace TphCoop.Core.Messages;

/// <summary>Where people are who moved a moment ago. The next one replaces it, so it may be lost.</summary>
public readonly struct PeopleMoved : IMessage
{
    /// <summary>How many fit into one message on the movement channel.</summary>
    public const int MaxCount = 60;

    public PeopleMoved(float time, float previous, IReadOnlyList<Step> steps)
    {
        Time = time;
        Previous = previous;
        Steps = steps;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    /// <summary>When the host looked the last time. Whoever was not sent then stood still until that moment.</summary>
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
            Steps[i].Place.Write(writer);
        }
    }

    internal static PeopleMoved Read(MessageReader reader)
    {
        var (time, previous) = (reader.Single(), reader.Single());
        var steps = new Step[reader.Count(MaxCount)];
        for (var i = 0; i < steps.Length; i++)
        {
            steps[i] = new Step(reader.EntityId(), Place.Read(reader));
        }

        return new PeopleMoved(time, previous, steps);
    }

    public readonly struct Step
    {
        public Step(int id, Place place)
        {
            Id = id;
            Place = place;
        }

        public int Id { get; }

        public Place Place { get; }
    }
}
