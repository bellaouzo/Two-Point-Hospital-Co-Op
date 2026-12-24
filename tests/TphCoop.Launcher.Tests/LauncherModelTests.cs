using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using TphCoop.Core.Launch;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class LauncherModelTests : GameTest
{
    private readonly TestFolder _other = new();

    private LauncherModel Make(params string[] steamFolders) =>
        new(MakeBundle(), new Steam(steamFolders), LauncherMemory.Load(_other.PathOf("launcher.json")), _ => IsRunning ? 1 : null);

    public override void Dispose()
    {
        _other.Dispose();
        base.Dispose();
    }

    [Fact]
    public void Starts_without_a_game_and_remembers_a_chosen_folder()
    {
        var launcher = Make();
        launcher.Refresh();
        Assert.Null(launcher.Game);
        Assert.Equal("One thing to fix", HealthCheck.Title(HealthCheck.Run(launcher, false)));

        launcher.ChooseFolder(_other.Root);
        Assert.True(launcher.WasWrongFolder);
        Assert.Null(launcher.Game);

        launcher.ChooseFolder(Root);
        Assert.False(launcher.WasWrongFolder);
        Assert.Equal(Root, launcher.Game!.FolderPath);

        var next = Make();
        next.Refresh();
        Assert.Equal(Root, next.Game!.FolderPath);
    }

    [Fact]
    public void Falls_back_to_Steam_when_the_chosen_folder_is_gone()
    {
        _other.Write(@"steam.exe");
        _other.Write(@"steamapps\appmanifest_535930.acf", "\"AppState\" { \"installdir\" \"Game\" }");
        var inSteam = Path.GetDirectoryName(_other.Write(@"steamapps\common\Game\TPH.exe"));
        var launcher = Make(_other.Root);
        launcher.Memory.GameFolder = PathOf("gone");
        launcher.Refresh();
        Assert.Equal(inSteam, launcher.Game!.FolderPath);
        Assert.True(launcher.IsSteamCopy);
        launcher.ChooseFolder(Root);
        Assert.False(launcher.IsSteamCopy);
    }

    [Fact]
    public void Steam_is_only_offered_for_a_Steam_copy()
    {
        _other.Write("steam.exe");
        _other.Write(@"steamapps\appmanifest_535930.acf", "\"AppState\" { \"installdir\" \"Game\" }");
        _other.Write(@"steamapps\common\Game\TPH.exe");
        var launcher = Make(_other.Root);
        launcher.Refresh();
        Assert.True(launcher.UsesSteam);
        Assert.Contains(HealthCheck.Run(launcher, false), line => line.Title == "Steam isn't running" && line.Status == CheckStatus.Attention);
        launcher.RememberWay(isSteam: false);
        Assert.False(launcher.UsesSteam);

        launcher.RememberWay(isSteam: true);
        launcher.ChooseFolder(Root);
        Assert.False(launcher.UsesSteam);
    }

    [Fact]
    public void The_choice_lies_in_the_game_folder_until_a_start_without_coop()
    {
        Write("TPH.exe");
        Directory.CreateDirectory(Path.Combine(Root, "BepInEx"));
        var launcher = Make();
        launcher.ChooseFolder(Root);
        var path = Path.Combine(Root, StartRequest.RelativePath);
        launcher.LeaveRequest(StartRequest.Host(false, 1, false));
        Assert.Equal(1, StartRequest.Take(path, DateTime.UtcNow)!.Slot);

        launcher.LeaveRequest(StartRequest.JoinByAddress("192.168.1.20"));
        launcher.LeaveRequest(null);
        Assert.False(File.Exists(path));
        launcher.LeaveRequest(null);
    }

    [Fact]
    public void A_failed_join_only_talks_about_an_address_when_there_was_one()
    {
        var log = CoopLog.Parse("2026-12-24T09:14:02.000Z client Info    [Session] Ended (NoAnswer): Nobody answered.");
        var byAddress = Trouble.ForJoin(log, false, "192.168.1.20", 28018);
        Assert.Contains("192.168.1.20, port 28018", byAddress.Text);
        Assert.Equal(TroubleAction.ChangeAddress, byAddress.Secondary.Action);
        var bySteam = Trouble.ForJoin(log, true, "192.168.1.20", 28018);
        Assert.DoesNotContain("192", bySteam.Text);
        Assert.Equal(TroubleAction.GoHome, bySteam.Secondary.Action);
    }

    [Fact]
    public void The_update_notice_can_be_switched_off()
    {
        Installer(MakeBundle("0.9.0", "old")).Install(Root);
        var launcher = Make();
        launcher.ChooseFolder(Root);
        Assert.True(launcher.ShowsUpdate);
        launcher.Memory.IsUpdateCheckOff = true;
        Assert.False(launcher.ShowsUpdate);
    }

    [Fact]
    public void The_help_page_puts_problems_first_and_counts_them()
    {
        Installer().Install(Root);
        File.Delete(PathOf("winhttp.dll"));
        Write(@"BepInEx\plugins\Other.dll");
        var launcher = Make();
        launcher.ChooseFolder(Root);
        var lines = HealthCheck.Run(launcher, false);

        // The made-up game has the wrong code as well.
        Assert.Equal("Three things to fix", HealthCheck.Title(lines));
        Assert.All(lines.Take(3), line => Assert.NotEqual(CheckStatus.Good, line.Status));
        Assert.Contains(lines, line => line.Detail.StartsWith("1 file is missing or changed."));
        Assert.DoesNotContain(lines, line => line.Title.Contains("Steam"));
    }

    [Fact]
    public void Every_installation_problem_has_a_text_that_says_what_happened()
    {
        foreach (InstallProblem problem in System.Enum.GetValues(typeof(InstallProblem)))
        {
            Assert.Contains("Nothing was changed.", Trouble.ForInstall(new InstallException(problem, "detail")).Text);
            var half = Trouble.ForInstall(new InstallException(problem, "detail", false), true);
            Assert.DoesNotContain("Nothing was changed.", half.Text);
            Assert.NotNull(half.Advice);
        }
    }

    [Fact]
    public void Only_a_game_from_this_folder_counts_as_running()
    {
        // A small Windows program under another name plays the game.
        const string Name = "TphCoopTestGame.exe";
        var folder = PathOf("running");
        Directory.CreateDirectory(folder);
        File.Copy(Path.Combine(System.Environment.SystemDirectory, "PING.EXE"), Path.Combine(folder, Name));
        File.Copy(Path.Combine(folder, Name), PathOf(Name));
        Assert.Null(RunningGame.Find(folder, Name));

        using var game = Process.Start(new ProcessStartInfo(Path.Combine(folder, Name), "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            Assert.Equal(game.Id, RunningGame.Find(folder, Name));
            Assert.Equal(game.Id, RunningGame.Find(folder.ToUpperInvariant() + "\\", Name));
            Assert.Null(RunningGame.Find(Root, Name));
        }
        finally
        {
            game.Kill();
            game.WaitForExit();
        }

        Assert.Null(RunningGame.Find(folder, Name));
    }
}
