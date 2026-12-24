using System;
using System.IO;
using TphCoop.Core.Launch;
using Xunit;

namespace TphCoop.Core.Tests;

public sealed class StartRequestTests : IDisposable
{
    private static readonly DateTime s_now = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    private readonly string _path = Path.GetTempFileName();

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void A_host_arrives_with_the_career()
    {
        StartRequest.Host(isBySteam: false, slot: 2, isNewCareer: true).Write(_path, s_now);
        var request = StartRequest.Take(_path, s_now.AddMinutes(1))!;

        Assert.Equal((StartMode.Host, false, 2, true), (request.Mode, request.IsBySteam, request.Slot, request.IsNewCareer));
    }

    [Fact]
    public void A_guest_arrives_with_the_address()
    {
        StartRequest.JoinByAddress("friend.example.org").Write(_path, s_now);
        var request = StartRequest.Take(_path, s_now)!;
        Assert.Equal((StartMode.Join, false, "friend.example.org"), (request.Mode, request.IsBySteam, request.Address));

        StartRequest.JoinBySteam().Write(_path, s_now);
        Assert.True(StartRequest.Take(_path, s_now)!.IsBySteam);
    }

    [Fact]
    public void It_counts_for_one_start_only()
    {
        StartRequest.JoinBySteam().Write(_path, s_now);
        Assert.NotNull(StartRequest.Take(_path, s_now));
        Assert.False(File.Exists(_path));
        Assert.Null(StartRequest.Take(_path, s_now));
    }

    [Fact]
    public void An_old_one_does_not_count_and_is_gone_too()
    {
        StartRequest.JoinBySteam().Write(_path, s_now);
        Assert.Null(StartRequest.Take(_path, s_now.AddMinutes(11)));
        Assert.False(File.Exists(_path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nonsense")]
    [InlineData("time=2026-12-24T10:00:00.0000000Z\nmode=Host\nsteam=False\nslot=3\nnew=False\n")]
    [InlineData("time=2026-12-24T10:00:00.0000000Z\nmode=Host\nsteam=False\nslot=-1\nnew=False\n")]
    [InlineData("time=2026-12-24T10:00:00.0000000Z\nmode=Host\nsteam=False\nslot=1\n")]
    [InlineData("time=2026-12-24T10:00:00.0000000Z\nmode=Join\nsteam=False\naddress=\n")]
    [InlineData("time=2026-12-24T10:00:00.0000000Z\nmode=Dance\nsteam=True\n")]
    public void A_damaged_one_does_not_count(string text)
    {
        File.WriteAllText(_path, text);
        Assert.Null(StartRequest.Take(_path, s_now));
    }
}
