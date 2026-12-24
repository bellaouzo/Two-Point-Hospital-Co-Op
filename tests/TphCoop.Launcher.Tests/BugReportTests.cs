using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class BugReportTests : TestFolder
{
    private static readonly Scrubber s_scrubber = new(new (string?, string)[]
    {
        ("hunter2", "<password>"), ("Al", "<player>"), ("friend.example.org", "<address>"), ("Greta Berg", "<player>"), ("", "<x>"), (null, "<x>"),
    });

    [Theory]
    [InlineData(@"C:\Users\Greta B\AppData\LocalLow\x.log", @"C:\Users\<user>\AppData\LocalLow\x.log")]
    [InlineData("c:/users/greta/AppData", "c:/users/<user>/AppData")]
    [InlineData(@"""C:\\Users\\greta\\AppData""", @"""C:\\Users\\<user>\\AppData""")]
    [InlineData("connected to 192.168.1.20:28018.", "connected to <address>:28018.")]
    [InlineData("from [2001:db8::ff00:42:8329]:28018", "from [<address>]:28018")]
    [InlineData("local fe80::1ff:fe23:4567:890a%12 up", "local <address> up")]
    [InlineData("network card 00:1A:2B:3C:4D:5E", "network card <address>")]
    [InlineData("user 76561198012345678 logged on", "user <steam-id> logged on")]
    [InlineData("STEAM_0:1:12345 and [U:1:24691]", "<steam-id> and <steam-id>")]
    [InlineData(@"D:\Steam\userdata\24691357\535930", @"D:\Steam\userdata\<steam-id>\535930")]
    [InlineData("password HUNTER2!", "password <password>!")]
    [InlineData("hello greta berg, al is here", "hello <player>, <player> is here")]
    [InlineData("mail to someone.else@example.com", "mail to <email>")]
    [InlineData("joining friend.example.org", "joining <address>")]
    public void Personal_things_are_replaced(string text, string expected) => Assert.Equal(expected, s_scrubber.Clean(text));

    [Theory]
    [InlineData("Also alright: initial value")]
    [InlineData("2026-12-24T09:13:30.290Z client Info    [Script] Step: status")]
    [InlineData("Mono.Cecil, Version=0.10.4.0, Culture=neutral")]
    [InlineData("at TH20.App::Update() in Game::cafe")]
    [InlineData("Two Point Hospital 1.29.52+2022-06-10.1022")]
    [InlineData("memory 12345678901234567890")]
    public void Useful_things_stay(string text) => Assert.Equal(text, s_scrubber.Clean(text));

    [Fact]
    public void The_report_holds_the_clean_logs_and_says_what_is_inside()
    {
        Write(@"game\BepInEx\coop.log", @"C:\Users\Greta\x with hunter2 from 10.0.0.7");
        var player = Write("Player.log", "Al plays");
        var logs = new[] { PathOf(@"game\BepInEx\coop.log"), PathOf(@"game\BepInEx\LogOutput.log"), player };
        var before = List();

        // The game still has its log open.
        using (new FileStream(player, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            var target = PathOf("desktop");
            Directory.CreateDirectory(target);
            var report = new BugReport(logs, "Folder: C:\\Users\\Greta\\Games", s_scrubber);
            var first = report.Save(target);
            Assert.Equal("coop-report.zip", Path.GetFileName(first));
            Assert.Equal("coop-report-2.zip", Path.GetFileName(report.Save(target)));

            Assert.Equal(new[] { "LogOutput.log", "Player.log", "coop.log", "facts.txt", "what-is-inside.txt" }, Names(first));
            Assert.Equal(@"C:\Users\<user>\x with <password> from <address>", Read(first, "coop.log"));
            Assert.Equal("<player> plays", Read(first, "Player.log"));
            Assert.Equal(@"Folder: C:\Users\<user>\Games", Read(first, "facts.txt"));
            Assert.Contains("does not exist", Read(first, "LogOutput.log"));
            Assert.Contains("not sent anywhere", Read(first, "what-is-inside.txt"));
        }

        Directory.Delete(PathOf("desktop"), true);
        Assert.Equal(before, List());
    }

    [Fact]
    public void A_very_long_log_is_cut_at_whole_lines()
    {
        var line = "talked to 192.168.100.200 about 76561198012345678\n";
        var log = Write("long.log", string.Concat(Enumerable.Repeat(line, 100_000)) + "the end");
        var text = Read(new BugReport(new[] { log }, "", s_scrubber).Save(Root), "long.log");
        Assert.True(text.Length < 5 * 1024 * 1024);
        Assert.EndsWith("the end", text);
        Assert.DoesNotContain("192", text);
        Assert.DoesNotContain("7656", text);
        Assert.Contains("left out the middle", text);
    }

    [Fact]
    public void Facts_say_that_there_is_a_password_but_not_which()
    {
        var settings = new CoopSettings { Name = "Greta", Password = "hunter2" };
        var facts = BugReport.DescribeFacts(null, null, GameTest.MakeBundle(), settings, false, false);
        Assert.Contains("Setting Password: set", facts);
        Assert.DoesNotContain("hunter2", facts);
        Assert.DoesNotContain("Greta", facts);
    }

    [Fact]
    public void The_scrubber_knows_this_PC()
    {
        var scrubber = BugReport.MakeScrubber(new CoopSettings { Password = "hunter2", Name = "Greta" }, "friend.example.org");
        var text = scrubber.Clean($"{Environment.MachineName} / {Environment.UserName} / hunter2 / Greta / friend.example.org");
        Assert.Equal("<pc> / <user> / <password> / <player> / <address>", text);
    }

    [Fact]
    public void No_half_report_is_left_when_saving_fails() =>
        Assert.ThrowsAny<IOException>(() => new BugReport(new string[0], "", s_scrubber).Save(PathOf("no such folder")));

    private static string[] Names(string zip)
    {
        using var archive = ZipFile.OpenRead(zip);
        return archive.Entries.Select(entry => entry.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
    }

    private static string Read(string zip, string name)
    {
        using var archive = ZipFile.OpenRead(zip);
        using var reader = new StreamReader(archive.GetEntry(name)!.Open());
        return reader.ReadToEnd();
    }
}
