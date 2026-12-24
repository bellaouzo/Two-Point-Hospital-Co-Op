using System;
using System.IO;
using System.Linq;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public sealed class LogTests : TestFolder
{
    private const string First = "2026-12-24T09:13:39.245Z solo   Info    [Startup] Main menu reached\n";
    private const string Fault = "2026-12-24T09:13:40.000Z host   Error   [Session] It failed\n    at Some.Place\n    at Another.Place\n";
    private const string Detail = "2026-12-24T09:13:41.000Z host   Debug   [Traffic] Sent Ready, 1 bytes\n";

    [Fact]
    public void Reads_only_what_is_new_and_only_whole_lines()
    {
        var path = Write("a.log", "one\ntw");
        var tail = new LogTail(path);
        Assert.Equal("one\n", tail.Read());
        Assert.Equal("", tail.Read());

        File.AppendAllText(path, "o\nthree\n");
        Assert.Equal("two\nthree\n", tail.Read());
        Assert.False(tail.IsNewFile);
    }

    [Fact]
    public void Starts_again_when_a_new_log_takes_the_place_of_the_old_one()
    {
        var path = Write("a.log", "a long line from yesterday\n");
        var tail = new LogTail(path);
        tail.Read();
        File.WriteAllText(path, "today\n");

        Assert.Equal("today\n", tail.Read());
        Assert.True(tail.IsNewFile);
    }

    [Fact]
    public void Of_a_long_log_only_whole_lines_at_the_end_are_read()
    {
        var tail = new LogTail(Write("a.log", "first line\nsecond line\nthird line\n"), maxLength: 15);
        Assert.Equal("third line\n", tail.Read());
    }

    [Fact]
    public void A_log_that_is_not_there_is_empty()
    {
        var tail = new LogTail(Path.Combine(Root, "nothing.log"));
        Assert.Equal("", tail.Read());
        Assert.False(tail.IsNewFile);
    }

    [Fact]
    public void Shows_the_parts_of_an_entry_and_keeps_long_ones_together()
    {
        var view = new LogView(LogKind.Coop, Write("coop.log", First + Fault + Detail));
        Assert.True(view.Refresh());
        Assert.False(view.Refresh());

        Assert.Equal(3, view.Entries.Count);
        Assert.Equal(("Startup", "Main menu reached"), (view.Entries[0].Source, view.Entries[0].Text));
        Assert.Equal(new DateTime(2026, 12, 24, 9, 13, 39, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss"), view.Entries[0].Time);
        Assert.True(view.Entries[1].IsError);
        Assert.Equal(3, view.Entries[1].Text.Split('\n').Length);
        Assert.True(view.Entries[2].IsDetail);
        Assert.False(view.Entries[2].IsProblem);
    }

    [Fact]
    public void The_rest_of_a_long_entry_can_arrive_later()
    {
        var path = Write("coop.log", "2026-12-24T09:13:40.000Z host   Error   [Session] It failed\n");
        var view = new LogView(LogKind.Coop, path);
        view.Refresh();
        File.AppendAllText(path, "    at Some.Place\n");
        view.Refresh();

        Assert.Equal("It failed\n    at Some.Place", Assert.Single(view.Entries).Text);
    }

    [Fact]
    public void Clearing_empties_the_file_and_later_lines_still_show()
    {
        var path = Write("coop.log", First + Fault);
        var view = new LogView(LogKind.Coop, path);
        view.Refresh();
        view.Clear();
        Assert.Empty(view.Entries);
        Assert.Equal(0, new FileInfo(path).Length);

        File.AppendAllText(path, Detail);
        view.Refresh();
        Assert.Equal("Sent Ready, 1 bytes", Assert.Single(view.Entries).Text);
    }

    [Fact]
    public void A_log_that_another_program_holds_is_not_cleared()
    {
        var path = Write("coop.log", First);
        var view = new LogView(LogKind.Coop, path);
        view.Refresh();
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            Assert.Throws<IOException>(view.Clear);
        }

        Assert.Single(view.Entries);
        Assert.Equal(First, File.ReadAllText(path));
    }

    [Fact]
    public void Understands_the_mod_loader_and_the_game()
    {
        var loader = new LogView(LogKind.Loader, Write("LogOutput.log", "[Warning:   BepInEx] Careful\r\n[Info   :Coop.Startup] Hello\r\n"));
        loader.Refresh();
        Assert.Equal(new[] { "BepInEx", "Coop.Startup" }, loader.Entries.Select(entry => entry.Source));
        Assert.True(loader.Entries[0].IsProblem);

        var game = new LogView(LogKind.Game, Write("Player.log", "Loading level\nNullReferenceException: Object\n  at X\nNo Errors: 0\n"));
        game.Refresh();
        Assert.Equal(new[] { false, true, false, false }, game.Entries.Select(entry => entry.IsError));
    }

    [Theory]
    [InlineData("192.168.1.20:28018", "192.168.1.20", 28018)]
    [InlineData("  friend.example.org:7000 ", "friend.example.org", 7000)]
    public void Takes_an_address_with_a_port_apart(string text, string address, int port)
    {
        Assert.True(FriendAddress.TrySplit(text, out var foundAddress, out var foundPort));
        Assert.Equal((address, port), (foundAddress, foundPort));
        Assert.Equal(text.Trim(), FriendAddress.Join(address, port));
    }

    [Theory]
    [InlineData("192.168.1.20")]
    [InlineData("192.168.1.20:")]
    [InlineData("192.168.1.20:99999")]
    [InlineData(":28018")]
    [InlineData("fe80::1")]
    [InlineData("")]
    public void Leaves_other_addresses_alone(string text) => Assert.False(FriendAddress.TrySplit(text, out _, out _));

    [Fact]
    public void The_launcher_only_writes_details_when_asked()
    {
        var path = Path.Combine(Root, "launcher.log");
        try
        {
            LauncherLog.Open(path);
            LauncherLog.Info("Test", "always");
            LauncherLog.Detail("Test", "not now");
            LauncherLog.IsVerbose = true;
            LauncherLog.Detail("Test", "now");
        }
        finally
        {
            LauncherLog.IsVerbose = false;
            LauncherLog.Open(null);
        }

        var view = new LogView(LogKind.Launcher, path);
        view.Refresh();

        // Other tests may write at the same time.
        Assert.Equal(new[] { "always", "now" }, view.Entries.Where(entry => entry.Source == "Test").Select(entry => entry.Text));
    }
}
