using System;
using System.Collections.Generic;
using System.Linq;
using TphCoop.Core.Messages;
using TphCoop.Core.Sync;
using Xunit;

namespace TphCoop.Core.Tests;

public class PlayheadTests
{
    private const float Frame = 1 / 60f;
    private const float Interval = 1 / 15f;

    [Theory]
    [InlineData(0, 1)]
    [InlineData(0, 3)]
    [InlineData(3, 1)]
    [InlineData(12, 1)]
    [InlineData(12, 3)]
    public void Everything_is_there_when_it_is_played(int maxLateness, float speed)
    {
        // Frames of delay that every message has, plus something different for each.
        const int way = 9;
        var random = new Random(1);
        var playhead = new Playhead(Interval);
        var arrivals = new List<(int Frame, float Time)>();
        var (newest, before, missing) = (0f, -1f, 0);
        for (var frame = 0; frame < 3600; frame++)
        {
            var host = frame / 60f * speed;
            if (frame % 4 == 0)
            {
                arrivals.Add((frame + way + random.Next(maxLateness + 1), host));
            }

            foreach (var (_, time) in arrivals.Where(arrival => arrival.Frame == frame))
            {
                newest = Math.Max(newest, time);
                playhead.Receive(time);
            }

            playhead.Advance(Frame * speed, speed);
            Assert.True(playhead.Now >= before || frame <= way + maxLateness, "It went back.");
            before = playhead.Now;
            if (frame > 600 && playhead.Now > newest)
            {
                missing++;
            }
        }

        Assert.Equal(0, missing);
        Assert.Equal(0, playhead.Jumps);
        Assert.InRange(playhead.Delay, Interval * 2.4f, (Interval * 2.6f) + ((maxLateness + 2) * Frame));
    }

    [Fact]
    public void Stands_still_while_the_hospital_is_paused()
    {
        var playhead = new Playhead(Interval);
        playhead.Receive(5);
        playhead.Advance(0, 0);
        var start = playhead.Now;
        playhead.Advance(0, 0);
        Assert.InRange(start, 5 - (Interval * 3), 5);
        Assert.Equal(start, playhead.Now);
    }

    [Fact]
    public void Jumps_when_it_is_far_behind()
    {
        var playhead = new Playhead(Interval);
        playhead.Receive(1);
        playhead.Advance(Frame, 1);
        playhead.Receive(30);
        playhead.Advance(Frame, 1);
        Assert.InRange(playhead.Now, 28, 30);
        Assert.Equal(1, playhead.Jumps);
    }

    [Fact]
    public void Walks_in_a_straight_line_and_turns_the_short_way()
    {
        var walk = new Walk();
        Assert.Null(walk.At(1));
        walk.Add(1, 0, StepKind.Start, new Place(0, 0, 0, 350, 1));
        walk.Add(2, 1, StepKind.Walk, new Place(1, 0, 0, 10, 1));
        var middle = walk.At(1.5f)!.Value;
        Assert.Equal(0.5f, middle.X, 3);
        Assert.Equal(0, middle.Heading % 360, 3);
        Assert.Equal(1, walk.At(9)!.Value.X);
    }

    [Fact]
    public void Somebody_who_stood_still_does_not_start_early()
    {
        var walk = new Walk();
        walk.Add(1, 0, StepKind.Start, new Place(0, 0, 0, 0, 0));
        walk.Add(10, 9, StepKind.Start, new Place(1, 0, 0, 0, 1));
        Assert.Equal(0, walk.At(8.9f)!.Value.X);
        Assert.Equal(0.5f, walk.At(9.5f)!.Value.X, 3);
    }

    [Fact]
    public void A_lost_message_makes_nobody_stop()
    {
        var walk = new Walk();
        walk.Add(1, 0, StepKind.Walk, new Place(0, 0, 0, 0, 1));
        walk.Add(3, 2, StepKind.Walk, new Place(2, 0, 0, 0, 1));
        Assert.Equal(1, walk.At(2)!.Value.X, 3);
    }

    [Fact]
    public void A_jump_is_not_a_walk()
    {
        var walk = new Walk();
        walk.Add(1, 0, StepKind.Start, new Place(0, 0, 0, 0, 0));
        walk.Add(2, 1, StepKind.Jump, new Place(20, 0, 0, 0, 0));
        Assert.Equal(0, walk.At(1.9f)!.Value.X);
        Assert.Equal(20, walk.At(2)!.Value.X);
    }
}
