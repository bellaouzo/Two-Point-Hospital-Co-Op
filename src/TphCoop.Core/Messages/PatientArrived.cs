using System.Collections.Generic;

namespace TphCoop.Core.Messages;

/// <summary>A new patient. What the game picks at random for them is in it, so nothing is picked again.</summary>
public readonly struct PatientArrived : IMessage
{
    public const int MaxNameBytes = 128;

    public PatientArrived(
        float time, int id, int number, int definition, int illness, bool isFemale, string firstName, string lastName, Place place, Looks looks)
    {
        Time = time;
        Id = id;
        Number = number;
        Definition = definition;
        Illness = illness;
        IsFemale = isFemale;
        FirstName = firstName;
        LastName = lastName;
        Place = place;
        Looks = looks;
    }

    /// <summary>On the host's stage clock, see <see cref="Sync.Playhead"/>.</summary>
    public float Time { get; }

    public int Id { get; }

    /// <summary>The second number that every person has. It is only in the name that developers see.</summary>
    public int Number { get; }

    public int Definition { get; }

    public int Illness { get; }

    public bool IsFemale { get; }

    /// <summary>The game's key for the name, because both players can use different languages.</summary>
    public string FirstName { get; }

    public string LastName { get; }

    public Place Place { get; }

    public Looks Looks { get; }

    public void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.EntityId(Id);
        writer.EntityId(Number);
        writer.ContentId(Definition);
        writer.ContentId(Illness);
        writer.Bool(IsFemale);
        writer.Text(FirstName, MaxNameBytes);
        writer.Text(LastName, MaxNameBytes);
        Place.Write(writer);
        Looks.Write(writer);
    }

    internal static PatientArrived Read(MessageReader reader) => new(
        reader.Single(),
        reader.EntityId(),
        reader.EntityId(),
        reader.ContentId(),
        reader.ContentId(),
        reader.Bool(),
        reader.Text(MaxNameBytes),
        reader.Text(MaxNameBytes),
        Place.Read(reader),
        Looks.Read(reader));
}

/// <summary>The parts that a person's body and clothes are made of, all as content IDs. 0 stands for none.</summary>
public readonly struct Looks
{
    public const int MaxParts = 64;

    public Looks(int skin, int eyes, int hair, int mask, IReadOnlyList<Part> body, IReadOnlyList<Part> maskParts)
    {
        Skin = skin;
        Eyes = eyes;
        Hair = hair;
        Mask = mask;
        Body = body;
        MaskParts = maskParts;
    }

    public int Skin { get; }

    public int Eyes { get; }

    public int Hair { get; }

    /// <summary>What an illness puts over the body, such as a light bulb for a head.</summary>
    public int Mask { get; }

    public IReadOnlyList<Part> Body { get; }

    public IReadOnlyList<Part> MaskParts { get; }

    internal void Write(MessageWriter writer)
    {
        writer.ContentId(Skin);
        writer.ContentId(Eyes);
        writer.ContentId(Hair);
        writer.ContentId(Mask);
        WriteParts(writer, Body);
        WriteParts(writer, MaskParts);
    }

    internal static Looks Read(MessageReader reader) => new(
        reader.ContentId(), reader.ContentId(), reader.ContentId(), reader.ContentId(), ReadParts(reader), ReadParts(reader));

    private static void WriteParts(MessageWriter writer, IReadOnlyList<Part> parts)
    {
        writer.Count(parts.Count, MaxParts);
        foreach (var part in parts)
        {
            writer.ContentId(part.Shape);
            writer.ContentId(part.Material0);
            writer.ContentId(part.Material1);
            writer.Byte(part.Use0);
            writer.Byte(part.Use1);
            writer.Byte(part.Tags);
        }
    }

    private static Part[] ReadParts(MessageReader reader)
    {
        var parts = new Part[reader.Count(MaxParts)];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = new Part(reader.ContentId(), reader.ContentId(), reader.ContentId(), reader.Byte(), reader.Byte(), reader.Byte());
        }

        return parts;
    }

    public readonly struct Part
    {
        public Part(int shape, int material0, int material1, byte use0, byte use1, byte tags)
        {
            Shape = shape;
            Material0 = material0;
            Material1 = material1;
            Use0 = use0;
            Use1 = use1;
            Tags = tags;
        }

        public int Shape { get; }

        public int Material0 { get; }

        public int Material1 { get; }

        /// <summary>What the first material is for, such as skin or hair.</summary>
        public byte Use0 { get; }

        public byte Use1 { get; }

        public byte Tags { get; }
    }
}
