using System.Collections.Generic;

namespace TphCoop.Core.Messages;

/// <summary>The parts that a person's body and clothes are made of, all as content IDs. 0 stands for none.</summary>
public readonly struct Looks
{
    public const int MaxParts = 64;

    public Looks(int skin, int eyes, int hair, int mask, int outfit, IReadOnlyList<Part> body, IReadOnlyList<Part> maskParts)
    {
        Skin = skin;
        Eyes = eyes;
        Hair = hair;
        Mask = mask;
        Outfit = outfit;
        Body = body;
        MaskParts = maskParts;
    }

    public int Skin { get; }

    public int Eyes { get; }

    public int Hair { get; }

    /// <summary>What an illness puts over the body, such as a light bulb for a head.</summary>
    public int Mask { get; }

    /// <summary>What staff wear instead of their normal clothes.</summary>
    public int Outfit { get; }

    public IReadOnlyList<Part> Body { get; }

    public IReadOnlyList<Part> MaskParts { get; }

    internal void Write(MessageWriter writer)
    {
        writer.ContentId(Skin);
        writer.ContentId(Eyes);
        writer.ContentId(Hair);
        writer.ContentId(Mask);
        writer.ContentId(Outfit);
        WriteParts(writer, Body);
        WriteParts(writer, MaskParts);
    }

    internal static Looks Read(MessageReader reader) => new(
        reader.ContentId(),
        reader.ContentId(),
        reader.ContentId(),
        reader.ContentId(),
        reader.ContentId(),
        ReadParts(reader),
        ReadParts(reader));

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
