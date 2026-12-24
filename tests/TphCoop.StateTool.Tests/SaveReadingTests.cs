using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace TphCoop.StateTool.Tests;

public class SaveReadingTests
{
    [Fact]
    public void Decodes_literals_and_overlapping_matches()
    {
        // "ab", then 10 more bytes copied from 2 bytes back, then the literal "!".
        byte[] packed = [0x26, (byte)'a', (byte)'b', 2, 0, 0x10, (byte)'!'];

        Assert.Equal("abababababab!", Encoding.ASCII.GetString(Lz4.Decode(packed, 13)));
    }

    [Theory]
    [InlineData(new byte[] { 0x20, 1 }, 2)] // Fewer bytes than promised.
    [InlineData(new byte[] { 0x10, 1, 9, 0 }, 9)] // Points to before the start.
    [InlineData(new byte[] { 0x10, 1, 0, 0 }, 9)] // Points to itself.
    [InlineData(new byte[] { 0xF0, 255, 255 }, 9)] // Length never ends.
    [InlineData(new byte[] { 0x10, 1 }, 5)] // Shorter than expected.
    public void Refuses_damaged_data(byte[] packed, int size)
    {
        Assert.Throws<InvalidDataException>(() => Lz4.Decode(packed, size));
    }

    [Fact]
    public void Reads_the_games_own_flavour_of_json()
    {
        var node = SaveJson.Parse("""{"a":[1,-2.5E-06,NaN,Infinity,true,null],"b":"x\u00e9\"\\\n\0","c":{},"a2":[]}""");

        Assert.Equal(["1", "-2.5E-06", "NaN", "Infinity", "true", "null"], node["a"]!.Items.Select(i => i.Text));
        Assert.Equal("x\u00e9\"\\\n\0", node["b"]!.Text);
        Assert.Empty(node["c"]!.Members);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"a\":1")]
    [InlineData("[1,]")]
    [InlineData("\"open")]
    [InlineData("\"\\u12\"")]
    [InlineData("what")]
    [InlineData("1 2")]
    public void Refuses_damaged_json(string text)
    {
        Assert.Throws<InvalidDataException>(() => SaveJson.Parse(text));
    }

    [Fact]
    public void Refuses_endless_nesting_instead_of_crashing()
    {
        Assert.Throws<InvalidDataException>(() => SaveJson.Parse(new string('[', 100_000)));
    }

    [Fact]
    public void Refuses_files_that_are_not_saves()
    {
        var path = Path.GetTempFileName();
        try
        {
            foreach (var bytes in new[] { [], new byte[10], new byte[100], Header(headerSize: int.MaxValue), Header(bodySize: int.MaxValue) })
            {
                File.WriteAllBytes(path, bytes);
                Assert.Throws<InvalidDataException>(() => SaveDocument.Load(path));
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static byte[] Header(int headerSize = 0, int bodySize = 0) =>
        [.. new[] { SaveDocument.LevelSignature, 3, headerSize, 0, 1, bodySize }.SelectMany(BitConverter.GetBytes), 0];
}
