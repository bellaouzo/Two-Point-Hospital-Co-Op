using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TphCoop.Core.Messages;
using Xunit;

namespace TphCoop.Core.Tests;

/// <summary>Checks every message in <see cref="MessageTypes.All"/>. A new message needs an example here.</summary>
public class MessageTests
{
    private static readonly byte[] s_hash = Enumerable.Range(1, Hello.HashSize).Select(n => (byte)n).ToArray();

    private static readonly Dictionary<MessageType, Example> s_examples = new()
    {
        [MessageTypes.Hello] = Of(
            MessageTypes.Hello, new Hello(MessageTypes.ProtocolVersion, "0.1.0", "1.29.52", s_hash, s_hash.Reverse().ToArray(), "Zoë", "secret")),
        [MessageTypes.Accept] = Of(MessageTypes.Accept, new Accept(0xDEADBEEF, "Zoë")),
        [MessageTypes.Reject] = Of(MessageTypes.Reject, new Reject(RejectReason.DifferentGame, 7, "0.2.0", "1.29.52")),
        [MessageTypes.Ready] = Of(MessageTypes.Ready, new Ready(300)),
        [MessageTypes.Goodbye] = Of(MessageTypes.Goodbye, new Goodbye(GoodbyeReason.Left)),
        [MessageTypes.Ping] = Of(MessageTypes.Ping, new Ping(123_456)),
        [MessageTypes.Pong] = Of(MessageTypes.Pong, new Pong(uint.MaxValue)),
        [MessageTypes.SnapshotBegin] = Of(MessageTypes.SnapshotBegin, new SnapshotBegin(3, "901", 38_000, 1_000_000, s_hash)),
        [MessageTypes.SnapshotChunk] = Of(MessageTypes.SnapshotChunk, new SnapshotChunk(new ArraySegment<byte>(s_hash))),
        [MessageTypes.HospitalStatus] = Of(MessageTypes.HospitalStatus, new HospitalStatus(HospitalState.Busy)),
        [MessageTypes.SnapshotProgress] = Of(MessageTypes.SnapshotProgress, new SnapshotProgress(3, 70_000)),
        [MessageTypes.ChangeSpeed] = Of(MessageTypes.ChangeSpeed, new ChangeSpeed(300, true, 2)),
        [MessageTypes.Clock] = Of(
            MessageTypes.Clock, new Clock(300, ClockState.Held, 2, 800, 3.25f, new GameClocks(3384.7f, 2945.9f, 101_541.26, 119.5, 12.75))),
    };

    public static IEnumerable<object[]> Ids => MessageTypes.All.Select(type => new object[] { type.Id });

    [Theory]
    [MemberData(nameof(Ids))]
    public void Comes_back_the_same(byte id)
    {
        var example = Get(id);
        var reader = Load(example.Data);

        // Every property, so that a field that was forgotten in Write or Read is noticed.
        var copy = example.Read(reader);
        reader.ExpectEnd();
        foreach (var property in copy.GetType().GetProperties())
        {
            Assert.Equal(property.GetValue(example.Message), property.GetValue(copy));
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Is_refused_when_cut_off_anywhere(byte id)
    {
        var example = Get(id);
        for (var length = 0; length < example.Data.Length; length++)
        {
            Assert.Throws<BadMessageException>(() => example.Read(Load(example.Data.Take(length).ToArray())));
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Random_data_never_causes_another_error(byte id)
    {
        var example = Get(id);
        var random = new Random(id);
        for (var i = 0; i < 5000; i++)
        {
            var data = example.Data.ToArray();
            for (var changes = random.Next(1, 4); changes > 0; changes--)
            {
                data[random.Next(data.Length)] = (byte)random.Next(256);
            }

            try
            {
                example.Read(Load(data));
            }
            catch (BadMessageException)
            {
                // The only error that is allowed.
            }
        }
    }

    [Fact]
    public void Numbers_are_used_once()
    {
        Assert.Equal(MessageTypes.All.Count, MessageTypes.All.Select(type => type.Id).Distinct().Count());
    }

    [Fact]
    public void Hello_from_another_protocol_version_still_says_who_it_is()
    {
        var writer = new MessageWriter();
        writer.Int32(99);
        writer.Text("9.0.0", Hello.MaxVersionBytes);
        writer.UInt32(0xFFFFFFFF);

        var reader = Load(writer.Written.ToArray());
        var hello = MessageTypes.Hello.Read(reader);

        reader.ExpectEnd();
        Assert.Equal(99, hello.Protocol);
        Assert.Equal("9.0.0", hello.ModVersion);
    }

    [Fact]
    public void The_document_describes_exactly_these_messages()
    {
        var text = File.ReadAllText(Path.Combine(RepositoryFolder(), "docs", "PROTOCOL.md"));
        var listed = Regex.Matches(text, @"^\| (\d+) \| \*\*(\w+)\*\* \| (\w+) \| (\w+) \|", RegexOptions.Multiline).Cast<Match>()
            .Select(m => $"{m.Groups[1]} {m.Groups[2]} {m.Groups[3]} {m.Groups[4]}");

        Assert.Equal(MessageTypes.All.Select(type => $"{type.Id} {type.Name} {type.Sender} {type.Channel}"), listed);
        Assert.Contains($"protocol version **{MessageTypes.ProtocolVersion}**", text);
    }

    private static Example Get(byte id)
    {
        var type = MessageTypes.All.Single(t => t.Id == id);
        return s_examples.TryGetValue(type, out var example) ? example : throw new InvalidOperationException($"{type} has no example.");
    }

    private static MessageReader Load(byte[] data)
    {
        var reader = new MessageReader();
        reader.Load(new ArraySegment<byte>(data));
        return reader;
    }

    private static Example Of<T>(MessageType<T> type, T message)
        where T : struct, IMessage
    {
        var writer = new MessageWriter();
        message.Write(writer);
        return new Example(message, writer.Written.ToArray(), reader => type.Read(reader));
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "TphCoop.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("The repository was not found.");
    }

    private sealed record Example(object Message, byte[] Data, Func<MessageReader, object> Read);
}
