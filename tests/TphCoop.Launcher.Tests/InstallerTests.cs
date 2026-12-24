using System;
using System.IO;
using System.Linq;
using System.Threading;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class InstallerTests : GameTest
{
    [Fact]
    public void Installs_every_file_and_lists_it()
    {
        Assert.Equal(InstallState.NotInstalled, State());
        Installer().Install(Root);

        Assert.Equal(InstallState.Ready, State());
        var list = InstallList.Load(Root)!;
        Assert.True(list.IsComplete);
        Assert.Equal("1.0.0", list.Version);
        Assert.Equal(7, list.FileCount);
        Assert.All(MakeBundle().Files, file => Assert.Equal(file.Content, File.ReadAllBytes(PathOf(file.Path))));
    }

    [Fact]
    public void Progress_ends_at_all_files()
    {
        var steps = new Steps();
        Installer().Install(Root, steps);
        Assert.Equal((7, 7), (steps.Last.Done, steps.Last.Total));
    }

    [Fact]
    public void Repairs_missing_and_damaged_files_and_leaves_the_others_alone()
    {
        Installer().Install(Root);
        File.Delete(PathOf("winhttp.dll"));
        Write(Plugin, "damaged");
        var untouched = PathOf(@"BepInEx\core\BepInEx.dll");
        var time = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(untouched, time);

        var status = InstallStatus.Check(Root, MakeBundle());
        Assert.Equal(InstallState.Damaged, status.State);
        Assert.Equal(new[] { "winhttp.dll", Plugin }, status.Damaged);

        Installer().Install(Root);
        Assert.Equal(InstallState.Ready, State());
        Assert.Equal(time, File.GetLastWriteTimeUtc(untouched));
    }

    [Fact]
    public void Repairs_a_write_protected_file()
    {
        Installer().Install(Root);
        Write(Plugin, "damaged");
        File.SetAttributes(PathOf(Plugin), FileAttributes.ReadOnly);
        Installer().Install(Root);
        Assert.Equal(InstallState.Ready, State());
    }

    [Fact]
    public void Finishes_an_installation_that_was_cut_off()
    {
        Installer().Install(Root);
        var list = InstallList.Load(Root)!;
        list.IsComplete = false;
        File.WriteAllBytes(PathOf(InstallList.RelativePath), JsonFile.Write(list));
        File.Delete(PathOf(Plugin));

        Assert.Equal(InstallState.Damaged, State());
        Installer().Install(Root);
        Assert.Equal(InstallState.Ready, State());
    }

    [Fact]
    public void Updates_and_deletes_files_that_are_no_longer_needed()
    {
        var before = List();
        Installer(MakeBundle("1.0.0", "one", @"BepInEx\plugins\TphCoop\Old.dll")).Install(Root);
        var newer = MakeBundle("1.1.0", "two", @"BepInEx\plugins\TphCoop\New.dll");
        Assert.Equal(InstallState.UpdateAvailable, State(newer));

        Installer(newer).Install(Root);
        Assert.Equal(InstallState.Ready, State(newer));
        Assert.False(File.Exists(PathOf(@"BepInEx\plugins\TphCoop\Old.dll")));
        Assert.Equal("1.1.0", InstallList.Load(Root)!.Version);

        Installer(newer).Remove(Root, false);
        Assert.Equal(before, List());
    }

    [Fact]
    public void Another_build_with_the_same_version_is_an_update()
    {
        Installer().Install(Root);
        Assert.Equal(InstallState.UpdateAvailable, State(MakeBundle("1.0.0", "rebuilt")));
    }

    [Fact]
    public void An_older_launcher_does_not_replace_a_newer_version()
    {
        Installer(MakeBundle("1.10.0")).Install(Root);
        var before = List();
        var older = MakeBundle("1.9.0", "older");
        Assert.Equal(InstallState.NewerInstalled, State(older));
        Fails(InstallProblem.LauncherTooOld, () => Installer(older).Install(Root));
        Assert.Equal(before, List());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void A_failure_in_the_middle_leaves_no_trace(int step)
    {
        var before = List();
        Fails(InstallProblem.WriteFailed, () => Installer().Install(Root, new Steps(step, () => throw new IOException("The disk is full."))));
        Assert.Equal(before, List());
    }

    [Fact]
    public void Cancelling_leaves_no_trace()
    {
        var before = List();
        using var cancel = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => Installer().Install(Root, new Steps(4, cancel.Cancel), cancel.Token));
        Assert.Equal(before, List());
    }

    [Fact]
    public void A_failed_update_brings_the_old_version_back()
    {
        Installer().Install(Root);
        var before = List();
        using (File.Open(PathOf(Plugin), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            // The last file cannot be written, after the others were already replaced.
            Fails(InstallProblem.WriteFailed, () => Installer(MakeBundle("2.0.0", "two")).Install(Root));
        }

        Assert.Equal(before, List());
        Assert.Equal(InstallState.Ready, State());
    }

    [Fact]
    public void A_file_that_disappears_again_is_noticed()
    {
        var before = List();

        // Like an antivirus program that removes a file as soon as it is there.
        var steps = new Steps(5, () => File.Delete(PathOf("winhttp.dll")));
        var exception = Fails(InstallProblem.FileTakenAway, () => Installer().Install(Root, steps));
        Assert.Equal("winhttp.dll", exception.Detail);
        Assert.Equal(before, List());
    }

    [Fact]
    public void Nothing_changes_while_the_game_runs()
    {
        IsRunning = true;
        var before = List();
        Fails(InstallProblem.GameRunning, () => Installer().Install(Root));
        Assert.Equal(before, List());

        IsRunning = false;
        Installer().Install(Root);
        IsRunning = true;
        before = List();
        Fails(InstallProblem.GameRunning, () => Installer().Remove(Root, true));
        Assert.Equal(before, List());
    }

    [Theory]
    [InlineData("winhttp.dll")]
    [InlineData("doorstop_config.ini")]
    [InlineData(@"BepInEx\core\BepInEx.dll")]
    public void Another_mod_loader_is_left_alone(string file)
    {
        Write(file, "from somebody else");
        Write(@"BepInEx\plugins\Other\Other.dll", "another mod");
        var before = List();
        Assert.Equal(InstallState.OtherLoader, State());
        Fails(InstallProblem.OtherLoader, () => Installer().Install(Root));
        Installer().Remove(Root, true);
        Assert.Equal(before, List());
    }

    [Theory]
    [InlineData(Plugin)]
    [InlineData(".doorstop_version")]
    public void A_file_in_the_way_is_never_replaced(string file)
    {
        Write(file, "from somebody else");
        var before = List();
        Assert.Equal(file, Fails(InstallProblem.FileInTheWay, () => Installer().Install(Root)).Detail);
        Assert.Equal(before, List());
    }

    [Fact]
    public void A_damaged_list_is_replaced_when_the_files_are_ours()
    {
        var before = List();
        Installer().Install(Root);
        Write(InstallList.RelativePath, "{ \"files\": [ { \"path\": ");
        Assert.Equal(InstallState.NotInstalled, State());
        Installer().Install(Root);
        Assert.Equal(InstallState.Ready, State());
        Installer().Remove(Root, false);
        Assert.Equal(before, List());
    }

    [Fact]
    public void A_damaged_list_does_not_make_other_files_ours()
    {
        Installer().Install(Root);
        Write(InstallList.RelativePath, "damaged");
        Write("winhttp.dll", "from somebody else");
        Fails(InstallProblem.FileInTheWay, () => Installer().Install(Root));
    }

    private sealed class Steps(int step = -1, Action? action = null) : IProgress<InstallProgress>
    {
        public InstallProgress Last { get; private set; }

        public void Report(InstallProgress value)
        {
            Last = value;
            if (value.Done == step)
            {
                action!();
            }
        }
    }
}
