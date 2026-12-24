using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class SafePathTests : TestFolder
{
    [Theory]
    [InlineData("winhttp.dll")]
    [InlineData("BepInEx/core/BepInEx.dll")]
    [InlineData(@"bepinex\plugins\TphCoop\LiteNetLib.dll")]
    [InlineData("preloader_20261224_101112_123.log")]
    public void Accepts_places_for_the_loader_and_the_mod(string path) =>
        Assert.StartsWith(Root + "\\", SafePath.Resolve(Root, path));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData("../winhttp.dll")]
    [InlineData("BepInEx/../TPH.exe")]
    [InlineData("BepInEx/../../elsewhere.dll")]
    [InlineData("BepInEx/.. /TPH.exe")]
    [InlineData("BepInEx//core")]
    [InlineData("BepInEx/core/")]
    [InlineData("/BepInEx/core")]
    [InlineData(@"C:\BepInEx\core")]
    [InlineData("C:winhttp.dll")]
    [InlineData(@"\\server\share\BepInEx")]
    [InlineData("BepInEx/file.dll:stream")]
    [InlineData("TPH.exe")]
    [InlineData("steam_appid.txt")]
    [InlineData("TPH_Data/Managed/Assembly-CSharp.dll")]
    [InlineData("other/winhttp.dll")]
    public void Refuses_everything_else(string path) => Assert.Throws<InvalidDataException>(() => SafePath.Resolve(Root, path));

    [Fact]
    public void An_archive_cannot_write_outside_the_game_folder()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            using var entry = archive.CreateEntry("BepInEx/../../evil.dll").Open();
            entry.WriteByte(1);
        }

        var game = PathOf("game");
        Directory.CreateDirectory(game);
        memory.Position = 0;
        var bundle = new Bundle("1.0", "1.0", Bundle.ReadLoader(memory));
        GameTest.Fails(InstallProblem.FileInTheWay, () => new Installer(bundle, _ => false).Install(game));
        Assert.Empty(Directory.EnumerateFileSystemEntries(game));
        Assert.False(File.Exists(PathOf("evil.dll")));
    }

    [Fact]
    public void A_linked_folder_is_refused()
    {
        var outside = PathOf("outside");
        var game = PathOf("game");
        Directory.CreateDirectory(outside);
        Directory.CreateDirectory(game);
        using (var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{game}\\BepInEx\" \"{outside}\"") { CreateNoWindow = true, UseShellExecute = false }))
        {
            process!.WaitForExit();
        }

        Assert.Throws<InvalidDataException>(() => SafePath.Resolve(game, @"BepInEx\core\BepInEx.dll"));
        GameTest.Fails(InstallProblem.FileInTheWay, () => new Installer(GameTest.MakeBundle(), _ => false).Install(game));
        Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
        Directory.Delete(Path.Combine(game, "BepInEx"));
    }

    [Fact]
    public void The_bundle_has_the_loader_switched_off_and_the_whole_mod()
    {
        var bundle = Bundle.Load();
        var paths = bundle.Files.Select(file => file.Path).ToList();
        Assert.All(paths, path => Assert.True(SafePath.IsAllowed(path)));
        Assert.Contains("winhttp.dll", paths);
        Assert.Contains(@"BepInEx\core\BepInEx.Preloader.dll", paths);
        foreach (var name in new[] { "TphCoop.Plugin.dll", "TphCoop.Core.dll", "LiteNetLib.dll" })
        {
            Assert.Contains($@"{Bundle.ModFolder}\{name}", paths);
        }

        var settings = Encoding.UTF8.GetString(bundle.Files.Single(file => file.Path == "doorstop_config.ini").Content);
        Assert.Contains("\nenabled = false\r\n", settings);
        Assert.DoesNotContain("enabled = true", settings);
        Assert.Matches(@"^\d+(\.\d+)+$", bundle.LoaderVersion);
    }

    [Theory]
    [InlineData("nothing here")]
    [InlineData("enabled = false")]
    [InlineData("enabled = true\r\nenabled = true")]
    public void An_unexpected_loader_file_is_refused(string text) =>
        Assert.Throws<InvalidDataException>(() => Bundle.SwitchOff(Encoding.UTF8.GetBytes(text)));
}
