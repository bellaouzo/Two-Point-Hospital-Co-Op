using System;
using System.IO;

namespace TphCoop.StateTool;

/// <summary>Decoder for the LZ4 block format that the game uses for save bodies.</summary>
public static class Lz4
{
    public static byte[] Decode(ReadOnlySpan<byte> source, int size)
    {
        var output = new byte[size];
        int read = 0, written = 0;

        while (read < source.Length)
        {
            int token = source[read++];

            var literals = Length(source, ref read, token >> 4);
            if (literals > source.Length - read || literals > size - written)
            {
                throw Damaged();
            }

            source.Slice(read, literals).CopyTo(output.AsSpan(written));
            read += literals;
            written += literals;
            if (read == source.Length)
            {
                break;
            }

            if (source.Length - read < 2)
            {
                throw Damaged();
            }

            var offset = source[read] | source[read + 1] << 8;
            read += 2;
            var match = Length(source, ref read, token & 15) + 4;
            if (offset == 0 || offset > written || match > size - written)
            {
                throw Damaged();
            }

            // Byte by byte, because a match may overlap the bytes it is producing.
            for (var i = 0; i < match; i++, written++)
            {
                output[written] = output[written - offset];
            }
        }

        return written == size ? output : throw Damaged();
    }

    private static int Length(ReadOnlySpan<byte> source, ref int read, int start)
    {
        var length = start;
        if (start != 15)
        {
            return length;
        }

        byte next;
        do
        {
            if (read >= source.Length || length > int.MaxValue - 255)
            {
                throw Damaged();
            }

            next = source[read++];
            length += next;
        }
        while (next == 255);

        return length;
    }

    private static InvalidDataException Damaged() => new("The compressed data is damaged.");
}
