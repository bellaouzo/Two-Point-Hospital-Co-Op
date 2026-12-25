using System.Collections.Generic;

namespace TphCoop.Core.Messages;

/// <summary>Something about how a person looks has changed: what they use, or an animation of them or of the thing they use.</summary>
public readonly struct PersonActed : IMessage
{
    public const int MaxActors = 16;
    public const int MaxSettings = 255;

    public PersonActed(float time, int id, bool isShown, int graph, int item, byte interaction, IReadOnlyList<Actor> actors)
    {
        Time = time;
        Id = id;
        IsShown = isShown;
        Graph = graph;
        Item = item;
        Interaction = interaction;
        Actors = actors;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    public int Id { get; }

    public bool IsShown { get; }

    /// <summary>Content ID of the set of animations that the person uses now.</summary>
    public int Graph { get; }

    /// <summary>Entity ID of the item that the person uses, or 0.</summary>
    public int Item { get; }

    /// <summary>Which of the item's interactions it is.</summary>
    public byte Interaction { get; }

    /// <summary>Only those that changed.</summary>
    public IReadOnlyList<Actor> Actors { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.EntityId(Id);
        writer.Bool(IsShown);
        writer.ContentId(Graph);
        writer.EntityId(Item);
        writer.Byte(Interaction);
        writer.Count(Actors.Count, MaxActors);
        for (var i = 0; i < Actors.Count; i++)
        {
            Actors[i].Write(writer);
        }
    }

    internal static PersonActed Read(MessageReader reader)
    {
        var (time, id, isShown, graph) = (reader.Single(), reader.EntityId(), reader.Bool(), reader.ContentId());
        var (item, interaction) = (reader.EntityId(), reader.Byte());
        var actors = new Actor[reader.Count(MaxActors)];
        for (var i = 0; i < actors.Length; i++)
        {
            actors[i] = Actor.Read(reader);
        }

        return new PersonActed(time, id, isShown, graph, item, interaction, actors);
    }

    /// <summary>One thing with animations: 0 is the person, 1 the item, and from 2 on the extra things that belong to the interaction.</summary>
    public readonly struct Actor
    {
        public Actor(byte number, IReadOnlyList<Setting> settings, Motion? motion)
        {
            Number = number;
            Settings = settings;
            Motion = motion;
        }

        public byte Number { get; }

        public IReadOnlyList<Setting> Settings { get; }

        /// <summary>Null when the same animation goes on.</summary>
        public Motion? Motion { get; }

        internal void Write(MessageWriter writer)
        {
            writer.Byte(Number);
            writer.Count(Settings.Count, MaxSettings);
            for (var i = 0; i < Settings.Count; i++)
            {
                writer.Byte(Settings[i].Number);
                writer.Single(Settings[i].Value);
            }

            writer.Bool(Motion != null);
            Motion?.Write(writer);
        }

        internal static Actor Read(MessageReader reader)
        {
            var number = reader.Byte();
            var settings = new Setting[reader.Count(MaxSettings)];
            for (var i = 0; i < settings.Length; i++)
            {
                settings[i] = new Setting(reader.Byte(), reader.Single());
            }

            return new Actor(number, settings, reader.Bool() ? PersonActed.Motion.Read(reader) : null);
        }
    }

    /// <summary>A value that the animations look at, such as "leave now". Yes and no are 1 and 0.</summary>
    public readonly struct Setting
    {
        public Setting(byte number, float value)
        {
            Number = number;
            Value = value;
        }

        public byte Number { get; }

        public float Value { get; }
    }

    /// <summary>An animation that has just begun.</summary>
    public readonly struct Motion
    {
        public Motion(int state, float progress, float length, float blend)
        {
            State = state;
            Progress = progress;
            Length = length;
            Blend = blend;
        }

        /// <summary>Unity's number for it, made from its name.</summary>
        public int State { get; }

        /// <summary>1 is the end. More when it repeats.</summary>
        public float Progress { get; }

        /// <summary>Seconds from the beginning to the end.</summary>
        public float Length { get; }

        /// <summary>Seconds for the change from the animation before, or 0 for none.</summary>
        public float Blend { get; }

        internal void Write(MessageWriter writer)
        {
            writer.Int32(State);
            writer.Single(Progress);
            writer.Single(Length);
            writer.Single(Blend);
        }

        internal static Motion Read(MessageReader reader) => new(reader.Int32(), reader.Single(), reader.Single(), reader.Single());
    }
}
