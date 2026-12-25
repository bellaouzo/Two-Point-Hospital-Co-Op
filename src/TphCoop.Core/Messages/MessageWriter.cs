using System;
using System.Text;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Messages;

/// <summary>Writes messages into one buffer that is used again and again. Numbers are little-endian.</summary>
public sealed class MessageWriter
{
    internal static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private byte[] _buffer = new byte[256];
    private int _length;

    /// <summary>What was written since the last <see cref="Clear"/>. Only valid until the next one.</summary>
    public ArraySegment<byte> Written => new(_buffer, 0, _length);

    public void Clear() => _length = 0;

    public void Byte(byte value)
    {
        Reserve(1);
        _buffer[_length++] = value;
    }

    public void Bool(bool value) => Byte(value ? (byte)1 : (byte)0);

    public void UInt32(uint value)
    {
        Reserve(4);
        _buffer[_length++] = (byte)value;
        _buffer[_length++] = (byte)(value >> 8);
        _buffer[_length++] = (byte)(value >> 16);
        _buffer[_length++] = (byte)(value >> 24);
    }

    public void Int16(short value)
    {
        Reserve(2);
        _buffer[_length++] = unchecked((byte)value);
        _buffer[_length++] = unchecked((byte)(value >> 8));
    }

    public void Int32(int value) => UInt32(unchecked((uint)value));

    public void Single(float value)
    {
        Reserve(4);
        Buffer.BlockCopy(BitConverter.GetBytes(value), 0, _buffer, _length, 4);
        _length += 4;
    }

    public void Double(double value)
    {
        var bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
        UInt32(unchecked((uint)bits));
        UInt32((uint)(bits >> 32));
    }

    /// <summary>1 byte for numbers up to 127, and at most 5.</summary>
    public void VarUInt(uint value)
    {
        while (value > 0x7F)
        {
            Byte((byte)(value | 0x80));
            value >>= 7;
        }

        Byte((byte)value);
    }

    /// <summary>An ID that the host gave to a room, item or person.</summary>
    public void EntityId(int id) => VarUInt(
        id >= 0 ? (uint)id : throw new ArgumentOutOfRangeException(nameof(id), id, "Entity IDs are never negative."));

    /// <summary>The save system's ID for game content, such as a room type or an illness.</summary>
    public void ContentId(int id) => Int32(id);

    /// <summary>The number of things that follow.</summary>
    public void Count(int count, int max)
    {
        if (count < 0 || count > max)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"The limit is {max}.");
        }

        VarUInt((uint)count);
    }

    public void Text(string value, int maxBytes)
    {
        var size = Utf8.GetByteCount(value);
        Count(size, maxBytes);
        Reserve(size);
        _length += Utf8.GetBytes(value, 0, value.Length, _buffer, _length);
    }

    /// <summary>Data whose size both sides know, such as a hash.</summary>
    public void Bytes(ArraySegment<byte> data)
    {
        Reserve(data.Count);
        Buffer.BlockCopy(data.Array!, data.Offset, _buffer, _length, data.Count);
        _length += data.Count;
    }

    private void Reserve(int size)
    {
        var needed = _length + size;
        if (needed > TransportLimits.MaxReliableSize)
        {
            throw new InvalidOperationException("The message is too large. It has to be split.");
        }

        if (needed > _buffer.Length)
        {
            Array.Resize(ref _buffer, Math.Min(TransportLimits.MaxReliableSize, Math.Max(needed, _buffer.Length * 2)));
        }
    }
}
