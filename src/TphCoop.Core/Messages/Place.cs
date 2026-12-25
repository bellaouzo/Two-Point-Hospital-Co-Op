using System;

namespace TphCoop.Core.Messages;

/// <summary>Where a person is, which way they look and how fast they walk. 9 bytes, or 7 on the ground.</summary>
public readonly struct Place
{
    /// <summary>Metres on each axis. Larger than any hospital.</summary>
    public const float Limit = 32767 / Scale;

    private const float Scale = 100;
    private const float HeadingScale = 65536 / 360f;
    private const float SpeedScale = 50;

    public Place(float x, float y, float z, float heading, float speed)
    {
        X = x;
        Y = y;
        Z = z;
        Heading = heading;
        Speed = speed;
    }

    public float X { get; }

    public float Y { get; }

    public float Z { get; }

    /// <summary>In degrees, from 0 to 360.</summary>
    public float Heading { get; }

    /// <summary>1 is this person's normal walk.</summary>
    public float Speed { get; }

    public bool IsSame(in Place other) =>
        X == other.X && Y == other.Y && Z == other.Z && Heading == other.Heading && Speed == other.Speed;

    /// <summary>What the other side will see, so that only visible changes are sent.</summary>
    public Place Round() => new(
        FromUnits(ToUnits(X)), FromUnits(ToUnits(Y)), FromUnits(ToUnits(Z)), ToHeading(Heading) / HeadingScale, ToSpeed(Speed) / SpeedScale);

    /// <summary>Almost everybody is, and then the height does not have to be sent.</summary>
    internal bool IsOnGround => ToUnits(Y) == 0;

    internal void Write(MessageWriter writer, bool withHeight = true)
    {
        writer.Int16(ToUnits(X));
        if (withHeight)
        {
            writer.Int16(ToUnits(Y));
        }

        writer.Int16(ToUnits(Z));
        writer.Int16(unchecked((short)ToHeading(Heading)));
        writer.Byte(ToSpeed(Speed));
    }

    internal static Place Read(MessageReader reader, bool withHeight = true) => new(
        FromUnits(reader.Int16()),
        withHeight ? FromUnits(reader.Int16()) : 0,
        FromUnits(reader.Int16()),
        unchecked((ushort)reader.Int16()) / HeadingScale,
        reader.Byte() / SpeedScale);

    private static short ToUnits(float metres) => (short)Math.Round(Math.Max(-Limit, Math.Min(Limit, metres)) * Scale);

    private static float FromUnits(short units) => units / Scale;

    private static ushort ToHeading(float degrees) => unchecked((ushort)(int)Math.Round((degrees % 360) * HeadingScale));

    private static byte ToSpeed(float speed) => (byte)Math.Round(Math.Max(0, Math.Min(5, speed)) * SpeedScale);
}
