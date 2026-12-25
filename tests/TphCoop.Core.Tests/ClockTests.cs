using TphCoop.Core.Messages;
using TphCoop.Core.Sync;
using Xunit;

namespace TphCoop.Core.Tests;

public class ClockTests
{
    private const float Day = 4;

    [Fact]
    public void Host_sends_changes_at_once_and_the_rest_regularly()
    {
        var host = new HostClock();

        Assert.True(host.IsDue(At(0), 10));
        Assert.False(host.IsDue(At(0.1f), 10.1));
        Assert.True(host.IsDue(At(0.1f, ClockState.Paused), 10.11));
        Assert.True(host.IsDue(At(0.1f, ClockState.Paused, speed: 2), 10.12));
        Assert.False(host.IsDue(At(0.1f, ClockState.Paused, speed: 2), 10.3));
        Assert.True(host.IsDue(At(0.1f, ClockState.Paused, speed: 2), 10.4));
    }

    [Fact]
    public void Host_sends_a_new_day_at_once()
    {
        var host = new HostClock();
        host.IsDue(At(3.99f), 10);

        Assert.True(host.IsDue(At(0, day: 101), 10.01));
    }

    [Fact]
    public void Host_carries_out_each_request_once()
    {
        var host = new HostClock();

        Assert.True(host.Accept(new ChangeSpeed(1, true, 1)));
        Assert.False(host.Accept(new ChangeSpeed(1, true, 1)));
        Assert.True(host.Accept(new ChangeSpeed(2, false, 1)));
        Assert.Equal(2u, host.LastRequest);
    }

    [Fact]
    public void Guest_goes_on_between_messages()
    {
        var guest = new GuestClock();
        guest.Receive(At(1), 10);

        Assert.Equal(1.4f, guest.TimeOfDay(10.2, 2, Day), 3);
    }

    [Fact]
    public void Guest_never_enters_a_day_before_the_host()
    {
        var guest = new GuestClock();
        guest.Receive(At(3.9f), 10);

        Assert.InRange(guest.TimeOfDay(10.9, 2, Day), 3.9f, 3.9999f);
    }

    [Theory]
    [InlineData(ClockState.Paused)]
    [InlineData(ClockState.Held)]
    public void Guest_stands_still_with_the_host(ClockState state)
    {
        var guest = new GuestClock();
        guest.Receive(At(1, state), 10);

        Assert.False(guest.IsRunning(10.1));
        Assert.Equal(1, guest.TimeOfDay(10.9, 2, Day));
    }

    [Fact]
    public void Guest_stops_when_the_host_is_silent()
    {
        var guest = new GuestClock();
        guest.Receive(At(0), 10);

        Assert.True(guest.IsRunning(10.5));
        Assert.False(guest.IsRunning(11.5));
        Assert.Equal(1, guest.TimeOfDay(20, 1, Day), 3);
    }

    [Fact]
    public void Guest_waits_for_the_answer_to_its_newest_request()
    {
        var guest = new GuestClock();
        guest.Receive(At(0), 10);
        Assert.True(guest.IsAnswered);

        Assert.Equal(1u, guest.Request(true, 1).Number);
        Assert.Equal(2u, guest.Request(false, 1).Number);
        guest.Receive(At(0, request: 1), 10.1);
        Assert.False(guest.IsAnswered);

        guest.Receive(At(0, request: 2), 10.2);
        Assert.True(guest.IsAnswered);
    }

    [Fact]
    public void Guest_counts_on_in_the_next_hospital()
    {
        var guest = new GuestClock();
        guest.Request(true, 1);
        guest.Forget();

        Assert.Null(guest.Last);
        Assert.False(guest.IsAnswered);
        Assert.Equal(2u, guest.Request(true, 1).Number);
    }

    private static Clock At(float timeOfDay, ClockState state = ClockState.Running, byte speed = 1, uint day = 100, uint request = 0) =>
        new(request, state, speed, day, timeOfDay, default);
}
