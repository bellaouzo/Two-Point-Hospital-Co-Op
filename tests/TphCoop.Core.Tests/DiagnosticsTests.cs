using System;
using System.Linq;
using TphCoop.Core.Diagnostics;
using Xunit;

namespace TphCoop.Core.Tests;

public class DiagnosticsTests
{
    private static readonly DateTime Time = new(2026, 12, 24, 7, 5, 9, 42, DateTimeKind.Utc);

    [Fact]
    public void A_line_shows_time_role_level_and_system()
    {
        Assert.Equal(
            "2026-12-24T07:05:09.042Z host   Error   [Rooms] Not built",
            LogLine.Format(Time, "host", "Error", "Rooms", "Not built"));
    }

    [Fact]
    public void Further_lines_are_indented()
    {
        var lines = LogLine.Format(Time, "client", "Info", "Rooms", "one\r\ntwo\nthree\n").Split('\n');

        Assert.Equal(3, lines.Length);
        Assert.All(lines.Skip(1), line => Assert.StartsWith("    ", line));
    }

    [Fact]
    public void A_repeated_error_is_logged_less_and_less()
    {
        var limiter = new RepeatLimiter();

        var logged = Enumerable.Range(0, 12_000).Select(_ => limiter.Count("a")).Where(count => count > 0);

        Assert.Equal(new[] { 1, 100, 1000, 10_000 }, logged);
        Assert.Equal(1, limiter.Count("b"));
    }

    [Fact]
    public void Endless_different_errors_do_not_fill_the_memory()
    {
        var limiter = new RepeatLimiter(maxKeys: 2);

        Assert.Equal(new[] { 1, 1, 0 }, new[] { "a", "b", "c" }.Select(limiter.Count));
    }
}
