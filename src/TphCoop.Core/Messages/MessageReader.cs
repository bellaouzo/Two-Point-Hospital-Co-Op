using System;
using System.Text;

namespace TphCoop.Core.Messages;

/// <summary>Reads what <see cref="MessageWriter"/> wrote. Data comes from another PC, so nothing in it is trusted.</summary>
/// <remarks>Every method throws <see cref="BadMessageException"/> when the data ends too early or breaks a limit.</remarks>
public sealed class MessageReader
{
    private byte[] _buffer = Array.Empty<byte>();
    private int _position;
    private int _end;

    public int Left => _end - _position;

    public void Load(ArraySegment<byte> data)
    {
        _buffer = data.Array!;
        _position = data.Offset;
        _end = data.Offset + data.Count;
    }

    public byte Byte()
    {
        Need(1);
        return _buffer[_position++];
    }

    public bool Bool() => Byte() switch
    {
        0 => false,
        1 => true,
        var other => throw new BadMessageException($"{other} is not yes or no."),
    };

    public uint UInt32()
    {
        Need(4);
        var value = _buffer[_position]
            | ((uint)_buffer[_position + 1] << 8)
            | ((uint)_buffer[_position + 2] << 16)
            | ((uint)_buffer[_position + 3] << 24);
        _position += 4;
        return value;
    }

    public short Int16()
    {
        Need(2);
        var value = unchecked((short)(_buffer[_position] | (_buffer[_position + 1] << 8)));
        _position += 2;
        return value;
    }

    public int Int32() => unchecked((int)UInt32());

    /// <summary>Never infinite and never "not a number", because one of those spreads through every calculation.</summary>
    public float Single()
    {
        Need(4);
        var value = BitConverter.ToSingle(_buffer, _position);
        _position += 4;
        return float.IsNaN(value) || float.IsInfinity(value) ? throw new BadMessageException("A number is not finite.") : value;
    }

    /// <summary>Always finite, like <see cref="Single"/>.</summary>
    public double Double()
    {
        var low = UInt32();
        var value = BitConverter.Int64BitsToDouble(unchecked((long)(((ulong)UInt32() << 32) | low)));
        return double.IsNaN(value) || double.IsInfinity(value) ? throw new BadMessageException("A number is not finite.") : value;
    }

    public uint VarUInt()
    {
        uint value = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var part = Byte();
            if (shift == 28 && part > 0x0F)
            {
                break;
            }

            value |= (uint)(part & 0x7F) << shift;
            if (part <= 0x7F)
            {
                return value;
            }
        }

        throw new BadMessageException("A number is too large.");
    }

    public int EntityId()
    {
        var id = VarUInt();
        return id <= int.MaxValue ? (int)id : throw new BadMessageException("An entity ID is too large.");
    }

    public int ContentId() => Int32();

    public int Count(int max)
    {
        var count = VarUInt();
        return count <= (uint)max ? (int)count : throw new BadMessageException($"{count} things were announced, but the limit is {max}.");
    }

    public string Text(int maxBytes)
    {
        var size = Count(maxBytes);
        Need(size);
        try
        {
            var text = MessageWriter.Utf8.GetString(_buffer, _position, size);
            _position += size;
            return text;
        }
        catch (DecoderFallbackException)
        {
            throw new BadMessageException("A text is not valid UTF-8.");
        }
    }

    /// <summary>The data is only valid until the next message is loaded.</summary>
    public ArraySegment<byte> Bytes(int size)
    {
        Need(size);
        var data = new ArraySegment<byte>(_buffer, _position, size);
        _position += size;
        return data;
    }

    /// <summary>Ignores the rest of the message. Only for messages from a different protocol version.</summary>
    public void SkipRest() => _position = _end;

    public void ExpectEnd()
    {
        if (Left > 0)
        {
            throw new BadMessageException($"{Left} bytes are left over.");
        }
    }

    private void Need(int size)
    {
        if (size > Left)
        {
            throw new BadMessageException($"The message ends too early: {size} bytes needed, {Left} left.");
        }
    }
}
