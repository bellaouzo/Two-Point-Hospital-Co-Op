using System;
using System.Linq;
using TphCoop.Core.Messages;
using TphCoop.Core.Transport;
using Xunit;

namespace TphCoop.Core.Tests;

public class MessageBufferTests
{
    [Fact]
    public void Everything_comes_back_as_it_was_written()
    {
        var reader = Copy(writer =>
        {
            writer.Byte(200);
            writer.Bool(true);
            writer.Int32(-1986);
            writer.UInt32(uint.MaxValue);
            writer.EntityId(int.MaxValue);
            writer.ContentId(int.MinValue);
            writer.Count(3, 3);
            writer.Text("Zoë 🏥", 32);
            writer.Bytes(new ArraySegment<byte>(new byte[] { 0, 1, 2, 3 }, 1, 2));
        });

        Assert.Equal(200, reader.Byte());
        Assert.True(reader.Bool());
        Assert.Equal(-1986, reader.Int32());
        Assert.Equal(uint.MaxValue, reader.UInt32());
        Assert.Equal(int.MaxValue, reader.EntityId());
        Assert.Equal(int.MinValue, reader.ContentId());
        Assert.Equal(3, reader.Count(3));
        Assert.Equal("Zoë 🏥", reader.Text(32));
        Assert.Equal(new byte[] { 1, 2 }, reader.Bytes(2).ToArray());
        reader.ExpectEnd();
    }

    [Theory]
    [InlineData(0u, 1)]
    [InlineData(127u, 1)]
    [InlineData(128u, 2)]
    [InlineData(16_383u, 2)]
    [InlineData(16_384u, 3)]
    [InlineData(uint.MaxValue, 5)]
    public void Small_numbers_take_little_space(uint value, int size)
    {
        var reader = Copy(writer => writer.VarUInt(value));

        Assert.Equal(size, reader.Left);
        Assert.Equal(value, reader.VarUInt());
    }

    [Fact]
    public void Numbers_are_little_endian()
    {
        var writer = new MessageWriter();
        writer.Int32(0x01020304);
        Assert.Equal(new byte[] { 4, 3, 2, 1 }, writer.Written.ToArray());
    }

    [Fact]
    public void Bad_data_is_refused()
    {
        Refuses(r => r.Bool(), 2);
        Refuses(r => r.VarUInt(), 0xFF, 0xFF, 0xFF, 0xFF, 0x10);
        Refuses(r => r.VarUInt(), 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF);
        Refuses(r => r.EntityId(), 0xFF, 0xFF, 0xFF, 0xFF, 0x0F);
        Refuses(r => r.Count(4), 5);
        Refuses(r => r.Text(8), 2, 0xC3, 0x28);
        Refuses(r => r.Text(8), 5, 65);
        Refuses(r => r.Text(2), 3, 65, 65, 65);
        Refuses(r => r.ExpectEnd(), 0);
    }

    [Fact]
    public void A_reader_never_leaves_its_part_of_a_shared_buffer()
    {
        var reader = new MessageReader();
        reader.Load(new ArraySegment<byte>(new byte[] { 9, 1, 2, 9, 9, 9 }, 1, 2));

        Assert.Throws<BadMessageException>(() => reader.Int32());
        Assert.Equal(1, reader.Byte());
        Assert.Equal(2, reader.Byte());
        Assert.Throws<BadMessageException>(() => reader.Byte());
    }

    [Fact]
    public void Writing_beyond_a_limit_is_a_mistake_in_our_own_code()
    {
        var writer = new MessageWriter();
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Text("abc", 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.EntityId(-1));

        writer.Bytes(new ArraySegment<byte>(new byte[TransportLimits.MaxReliableSize - writer.Written.Count]));
        Assert.Throws<InvalidOperationException>(() => writer.Byte(1));
    }

    private static MessageReader Copy(Action<MessageWriter> write)
    {
        var writer = new MessageWriter();
        write(writer);
        var reader = new MessageReader();
        reader.Load(new ArraySegment<byte>(writer.Written.ToArray()));
        return reader;
    }

    private static void Refuses(Action<MessageReader> read, params byte[] data)
    {
        var reader = new MessageReader();
        reader.Load(new ArraySegment<byte>(data));
        Assert.Throws<BadMessageException>(() => read(reader));
    }
}
