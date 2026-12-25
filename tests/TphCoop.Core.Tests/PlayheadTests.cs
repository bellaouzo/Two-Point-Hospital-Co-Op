using System;
using TphCoop.Core.Messages;
using TphCoop.Core.Sync;
using Xunit;

namespace TphCoop.Core.Tests;

public class PlayheadTests
{
    private const float Frame = 1 / 60f;
    private const float Delay = 0.2f;

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Stays_the_delay_behind_and_never_goes_back(int lateness)
    {
        var playhead = new Playhead();
        var random = new Random(1);
        var host = 0f;
        var before = 0f;
        for (var frame = 0; frame < 1200; frame++)
        {
            host += Frame;
            if (frame % 4 == 0)
            {
                playhead.Receive(host - (random.Next(lateness + 1) * Frame));
            }

            playhead.Advance(Frame, Delay);
            Assert.True(playhead.Now >= before);
            Assert.True(playhead.Now - before < Frame * 1.2f || frame == 0);
            before = playhead.Now;
        }

        Assert.InRange(host - playhead.Now, Delay - 0.02f, Delay + 0.12f);
        Assert.Equal(0, playhead.Jumps);
    }

    [Fact]
    public void Stands_still_while_the_hospital_is_paused()
    {
        var playhead = new Playhead();
        playhead.Receive(5);
        playhead.Advance(0, Delay);
        Assert.Equal(5, playhead.Now);
    }

    [Fact]
    public void Jumps_when_it_is_far_behind()
    {
        var playhead = new Playhead();
        playhead.Receive(1);
        playhead.Advance(Frame, Delay);
        playhead.Receive(30);
        playhead.Advance(Frame, Delay);
        Assert.InRange(playhead.Now, 29.5f, 30);
        Assert.Equal(1, playhead.Jumps);
    }

    [Fact]
    public void Walks_in_a_straight_line_and_turns_the_short_way()
    {
        var walk = new Walk();
        Assert.Null(walk.At(1));
        walk.Add(1, 0, new Place(0, 0, 0, 350, 1));
        walk.Add(2, 1, new Place(1, 0, 0, 10, 1));
        var middle = walk.At(1.5f)!.Value;
        Assert.Equal(0.5f, middle.X, 3);
        Assert.Equal(0, middle.Heading % 360, 3);
        Assert.Equal(1, walk.At(9)!.Value.X);
    }

    [Fact]
    public void Somebody_who_stood_still_does_not_start_early()
    {
        var walk = new Walk();
        walk.Add(1, 0, new Place(0, 0, 0, 0, 0));
        walk.Add(10, 9, new Place(1, 0, 0, 0, 1));
        Assert.Equal(0, walk.At(8.9f)!.Value.X);
        Assert.Equal(0.5f, walk.At(9.5f)!.Value.X, 3);
    }

    [Fact]
    public void A_jump_is_not_a_walk()
    {
        var walk = new Walk();
        walk.Add(1, 0, new Place(0, 0, 0, 0, 0));
        walk.Add(2, 1, new Place(20, 0, 0, 0, 0));
        Assert.Equal(0, walk.At(1.9f)!.Value.X);
        Assert.Equal(20, walk.At(2)!.Value.X);
    }
}
