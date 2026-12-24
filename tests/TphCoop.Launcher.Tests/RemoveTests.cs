using System.IO;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class RemoveTests : GameTest
{
    private void PlayOnce()
    {
        // What the loader and the mod leave behind after a game.
        Write(@"BepInEx\LogOutput.log");
        Write(@"BepInEx\LogOutput.log.1");
        Write(@"BepInEx\coop.log");
        Write(@"BepInEx\tphcoop-start.txt");
        Write(@"BepInEx\cache\chainloader_typeloader.dat");
        Write(@"BepInEx\config\BepInEx.cfg");
        Write("preloader_20261224_101112_123.log");
        Directory.CreateDirectory(PathOf(@"BepInEx\patchers"));
        new CoopSettings { Name = "Someone" }.Save(Root);
    }

    [Fact]
    public void The_folder_is_the_same_as_before()
    {
        var before = List();
        Installer().Install(Root);
        PlayOnce();
        Installer().Remove(Root, deleteSettings: true);
        Assert.Equal(before, List());
        Assert.Equal(InstallState.NotInstalled, State());
    }

    [Fact]
    public void Settings_stay_unless_the_player_agrees()
    {
        var before = List();
        Installer().Install(Root);
        PlayOnce();
        Installer().Remove(Root, deleteSettings: false);
        Assert.Equal("Someone", CoopSettings.Load(Root).Name);
        Assert.Equal(before.Count + 3, List().Count);

        // The folders that stayed behind are still ours the next time.
        Installer().Install(Root);
        Assert.Equal("Someone", CoopSettings.Load(Root).Name);
        Installer().Remove(Root, deleteSettings: true);
        Assert.Equal(before, List());
    }

    [Fact]
    public void Other_mods_and_their_settings_stay()
    {
        Installer().Install(Root);
        var plugin = Write(@"BepInEx\plugins\Other\Other.dll", "another mod");
        var settings = Write(@"BepInEx\config\other.cfg", "its settings");
        PlayOnce();
        Assert.Equal(new[] { "Other.dll" }, InstallStatus.Check(Root, MakeBundle()).OtherMods);

        Installer().Remove(Root, deleteSettings: true);
        Assert.Equal("another mod", File.ReadAllText(plugin));
        Assert.Equal("its settings", File.ReadAllText(settings));
        Assert.True(File.Exists(PathOf(@"BepInEx\config\BepInEx.cfg")));
        Assert.False(File.Exists(PathOf(@"BepInEx\core\BepInEx.dll")));
        Assert.False(Directory.Exists(PathOf(Bundle.ModFolder)));
    }

    [Fact]
    public void What_was_there_before_the_loader_stays()
    {
        Write(@"BepInEx\config\BepInEx.cfg", "from an old loader");
        Write(@"BepInEx\LogOutput.log", "an old log");
        Write(@"BepInEx\plugins\Old\Old.dll", "an old mod");
        Directory.CreateDirectory(PathOf(@"BepInEx\patchers"));
        var before = List();
        Installer().Install(Root);
        Installer().Install(Root);
        Installer().Remove(Root, deleteSettings: true);
        Assert.Equal(before, List());
    }

    [Fact]
    public void Repairing_does_not_forget_which_folders_are_ours()
    {
        var before = List();
        Installer().Install(Root);
        File.Delete(PathOf(Plugin));
        Installer().Install(Root);
        Installer().Remove(Root, false);
        Assert.Equal(before, List());
    }

    [Fact]
    public void A_file_in_use_brings_everything_back()
    {
        Installer().Install(Root);
        PlayOnce();
        var before = List();
        using (File.Open(PathOf(@"BepInEx\coop.log"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Fails(InstallProblem.WriteFailed, () => Installer().Remove(Root, true));
        }

        Assert.Equal(before, List());
    }

    [Theory]
    [InlineData("TPH.exe")]
    [InlineData(@"TPH_Data\\Managed\\Assembly-CSharp.dll")]
    [InlineData(@"BepInEx\\..\\TPH.exe")]
    [InlineData(@"..\\outside.txt")]
    [InlineData(@"C:\\Windows\\notepad.exe")]
    public void A_changed_list_cannot_delete_anything_else(string path)
    {
        Installer().Install(Root);
        var list = File.ReadAllText(PathOf(InstallList.RelativePath));
        Write(InstallList.RelativePath, list.Replace("winhttp.dll", path));
        var before = List();
        Installer().Remove(Root, true);
        Assert.Equal(before, List());
        Assert.Null(InstallList.Load(Root));
    }
}
