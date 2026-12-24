using System;
using System.IO;
using TphCoop.Core.Diagnostics;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class StartWatcherTests : TestFolder
{
    private static readonly DateTime s_start = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);

    private static CoopLog Log(params string[] lines) => CoopLog.Parse(string.Join("\n", lines));

    // Uses the mod's own format, so a change there breaks these tests.
    private static string Line(string system, string text, string level = "Info") => LogLine.Format(s_start, "solo", level, system, text);

    private static readonly string s_menu = Line("Startup", "Main menu reached, 31.2 seconds after the start");

    private static StartWatcher Watch(PlayMode mode) => new(mode, s_start, 35);

    private static StartPhase At(StartWatcher watcher, double seconds, bool isRunning, CoopLog? log = null, bool hasWindow = false)
    {
        watcher.Update(s_start.AddSeconds(seconds), isRunning, hasWindow, log ?? new CoopLog());
        return watcher.Phase;
    }

    [Fact]
    public void A_normal_start_goes_from_waiting_to_open_to_closed()
    {
        var watcher = Watch(PlayMode.Host);
        Assert.Equal(StartPhase.Waiting, At(watcher, 1, false));
        Assert.Equal(StartPhase.Loading, At(watcher, 5, true));
        Assert.Equal(StartPhase.Loading, At(watcher, 20, true, Log(Line("Startup", "Two Point Hospital Co-op 0.1.0"))));
        Assert.Equal(StartPhase.Open, At(watcher, 35, true, Log(s_menu)));
        Assert.False(watcher.IsCoopMissing);
        Assert.Equal(StartPhase.Open, At(watcher, 3000, true));
        Assert.Equal(StartPhase.Closed, At(watcher, 3001, false));
    }

    [Fact]
    public void A_restart_through_Steam_is_not_a_closed_game()
    {
        var watcher = Watch(PlayMode.Host);
        At(watcher, 2, true);
        Assert.Equal(StartPhase.Loading, At(watcher, 3, false));
        Assert.Equal(StartPhase.Loading, At(watcher, 10, false));
        Assert.Equal(StartPhase.Loading, At(watcher, 11, true));
        Assert.Equal(StartPhase.Closed, At(watcher, 30, false));
    }

    [Fact]
    public void A_lost_switch_is_noticed()
    {
        var watcher = Watch(PlayMode.Join);
        At(watcher, 2, true);
        Assert.Equal(StartPhase.Loading, At(watcher, 30, true));
        Assert.Equal(StartPhase.Open, At(watcher, 60, true));
        Assert.True(watcher.IsCoopMissing);

        // A very slow PC can still get there.
        Assert.Equal(StartPhase.Open, At(watcher, 90, true, Log(s_menu)));
        Assert.False(watcher.IsCoopMissing);
    }

    [Fact]
    public void The_reason_of_the_mod_is_passed_on()
    {
        var watcher = Watch(PlayMode.Host);
        At(watcher, 5, true, Log(Line("Startup", "Co-op is off. The mod could not attach to the game.", "Error")));
        Assert.Equal(StartPhase.Open, watcher.Phase);
        Assert.StartsWith("Co-op is off.", watcher.OffReason);
    }

    [Fact]
    public void A_game_that_never_opens_is_given_up()
    {
        var watcher = Watch(PlayMode.Host);
        Assert.Equal(StartPhase.Waiting, At(watcher, 100, false));
        Assert.Equal(StartPhase.DidNotOpen, At(watcher, 200, false));
    }

    [Fact]
    public void The_normal_game_needs_no_log()
    {
        var watcher = Watch(PlayMode.Solo);
        Assert.Equal(StartPhase.Loading, At(watcher, 2, true, hasWindow: true));
        Assert.Equal(StartPhase.Open, At(watcher, 20, true, hasWindow: true));
        Assert.False(watcher.IsCoopMissing);
    }

    [Fact]
    public void The_bar_never_goes_back_or_past_the_end()
    {
        var watcher = Watch(PlayMode.Host);
        var before = -1.0;
        for (var second = 0; second < 600; second += 5)
        {
            var now = watcher.Progress(s_start.AddSeconds(second));
            Assert.InRange(now, before, 1);
            before = now;
        }
    }

    [Theory]
    [InlineData("NoAnswer", true)]
    [InlineData("Refused", false)]
    [InlineData("JoinStopped", false)]
    public void A_failed_join_is_read_from_the_log(string reason, bool hadNoAnswer)
    {
        var log = Log(Line("Session", "Connecting"), Line("Session", $"Ended ({reason}): The text for the player."));
        Assert.Equal("The text for the player.", log.JoinProblem);
        Assert.Equal(hadNoAnswer, log.HadNoAnswer);
    }

    [Fact]
    public void A_join_that_worked_later_is_no_problem()
    {
        var log = Log(
            Line("Session", "Ended (NoAnswer): Nobody answered."), Line("Session", "Connecting"), Line("Session", "Joined, session 12345678"),
            Line("Session", "Ended (Left): You left."));
        Assert.Null(log.JoinProblem);
    }

    [Fact]
    public void An_old_log_does_not_count()
    {
        var path = Write(CoopLog.RelativePath, s_menu + "\n");
        File.SetLastWriteTimeUtc(path, s_start.AddMinutes(-1));
        Assert.False(Read().IsCoopOn);
        File.SetLastWriteTimeUtc(path, s_start.AddMinutes(1));
        using var game = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        Assert.True(Read().HasMenu);
    }

    [Fact]
    public void Knows_whether_the_friend_is_connected()
    {
        var joined = Line("Session", "Joined, session 12345678");
        Assert.True(Log(Line("Session", "Waiting for a player"), joined, Line("Session", "Bad data: x")).IsConnected);
        Assert.False(Log(joined, Line("Session", "Ended (OtherLeft): Your friend left.")).IsConnected);
        Assert.False(Log(joined, Line("Session", "Session closed")).IsConnected);
    }

    [Fact]
    public void A_second_start_begins_with_an_empty_log()
    {
        var path = Write(CoopLog.RelativePath, s_menu + "\n" + Line("Session", "Joined, session 12345678") + "\n");
        var log = CoopLog.Of(Root, DateTime.UtcNow.AddMinutes(-1));
        log.Refresh();
        Assert.True(log.HasMenu && log.IsConnected);

        File.WriteAllText(path, Line("Startup", "Hello") + "\n");
        log.Refresh();
        Assert.True(log.IsCoopOn);
        Assert.False(log.HasMenu || log.IsConnected);
    }

    private CoopLog Read()
    {
        var log = CoopLog.Of(Root, s_start);
        log.Refresh();
        return log;
    }

    [Fact]
    public void Lines_of_other_systems_are_ignored()
    {
        var log = Log("nonsense", Line("Script", "Main menu reached"), Line("Rooms", "Ended (NoAnswer): x"));
        Assert.False(log.HasMenu);
        Assert.Null(log.JoinProblem);
    }
}
