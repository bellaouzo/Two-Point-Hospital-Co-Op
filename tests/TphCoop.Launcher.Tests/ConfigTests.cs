using System.IO;
using System.Linq;
using TphCoop.Core.Transport;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class ConfigTests : TestFolder
{
    // The way the mod loader writes it, with things the launcher does not know.
    private const string Existing =
        "## Settings file was created by plugin Two Point Hospital Co-op v0.1.0\r\n## Plugin GUID: tphcoop\r\n\r\n[Later]\r\n\r\n" +
        "## Not known to this launcher\r\n# Setting type: Int32\r\nCursorSize = 3\r\n\r\n[Start]\r\n\r\n## Go straight to loading.\r\n" +
        "# Setting type: Boolean\r\n# Default value: true\r\nSkipIntro = false\r\nPort = 5\r\n\r\n";

    private string Settings => PathOf(CoopSettings.RelativePath);

    [Fact]
    public void A_missing_file_gives_the_defaults()
    {
        var settings = CoopSettings.Load(Root);
        Assert.True(settings.SkipIntro);
        Assert.Equal(DirectIpTransport.DefaultPort, settings.Port);
        Assert.Equal("", settings.Name);
        Assert.Equal("", settings.Password);
    }

    [Theory]
    [InlineData("Greta", "secret")]
    [InlineData("", "")]
    [InlineData("Zoë \"The Boss\" O'Neil", "a = b # [c] ;")]
    [InlineData("名前", "#1")]
    public void Values_come_back_as_they_were(string name, string password)
    {
        new CoopSettings { Name = name, Password = password, Port = 1234, SkipIntro = false, IsVerbose = true }.Save(Root);
        var settings = CoopSettings.Load(Root);
        Assert.Equal((name, password, 1234, false), (settings.Name, settings.Password, settings.Port, settings.SkipIntro));
        Assert.True(settings.IsVerbose);
    }

    [Fact]
    public void The_new_file_has_the_format_of_the_mod_loader()
    {
        new CoopSettings { Name = "Greta" }.Save(Root);
        var text = File.ReadAllText(Settings);
        Assert.StartsWith("[Start]\r\n\r\n## ", text);
        Assert.Contains("\r\n# Setting type: Boolean\r\n# Default value: true\r\nSkipIntro = true\r\n\r\n[Player]\r\n", text);
        Assert.Contains("\r\nName = Greta\r\n", text);
        Assert.Contains("[Connection]\r\n", text);
        Assert.Contains("\r\nPort = 28018\r\n", text);
        Assert.Contains("\r\nPassword = \r\n", text + "\r\n");
        Assert.NotEqual(0xEF, File.ReadAllBytes(Settings)[0]);
    }

    [Fact]
    public void Unknown_settings_comments_and_order_stay()
    {
        Write(CoopSettings.RelativePath, Existing);
        var settings = CoopSettings.Load(Root);
        Assert.False(settings.SkipIntro);

        // "Port" exists in the wrong section, and that one is somebody else's.
        Assert.Equal(DirectIpTransport.DefaultPort, settings.Port);
        settings.SkipIntro = true;
        settings.Port = 9000;
        settings.Save(Root);

        var lines = File.ReadAllLines(Settings);
        var old = Existing.Replace("SkipIntro = false", "SkipIntro = true").TrimEnd().Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        Assert.Equal(old, lines.Take(old.Length));
        Assert.Contains("Port = 9000", lines);
        Assert.False(File.Exists(Settings + ".new"));

        // Saving the same again changes nothing.
        var once = File.ReadAllText(Settings);
        CoopSettings.Load(Root).Save(Root);
        Assert.Equal(once, File.ReadAllText(Settings));
    }

    [Fact]
    public void A_missing_setting_is_added_to_its_section()
    {
        var file = ConfigFile.Parse("[Player]\n\nOther = 1\n\n[Connection]\nPort = 1");
        file.Set("Player", "Name", "Greta", "Your name.", "String", "");
        Assert.Equal(
            "[Player]\r\n\r\nOther = 1\r\n\r\n## Your name.\r\n# Setting type: String\r\n# Default value: \r\nName = Greta\r\n\r\n[Connection]\r\nPort = 1\r\n",
            file.ToString());
    }

    [Theory]
    [InlineData("Port = lots", 28018)]
    [InlineData("Port = 0", 28018)]
    [InlineData("Port = 65536", 28018)]
    [InlineData("Port=70\nPort =  80 ", 80)]
    [InlineData("# Port = 80", 28018)]
    public void Odd_ports_are_ignored(string line, int port)
    {
        Write(CoopSettings.RelativePath, "[Connection]\n" + line);
        Assert.Equal(port, CoopSettings.Load(Root).Port);
    }

    [Theory]
    [InlineData("28018", true)]
    [InlineData(" 1 ", true)]
    [InlineData("0", false)]
    [InlineData("65536", false)]
    [InlineData("-5", false)]
    [InlineData("1e3", false)]
    [InlineData("", false)]
    [InlineData("99999999999999", false)]
    public void Ports_are_checked(string text, bool isGood) => Assert.Equal(isGood, CoopSettings.TryReadPort(text, out _));

    [Theory]
    [InlineData("fine", true)]
    [InlineData("two words", true)]
    [InlineData(" space", false)]
    [InlineData("back\\slash", false)]
    [InlineData("tab\there", false)]
    public void Texts_that_the_mod_loader_would_change_are_refused(string text, bool isGood) =>
        Assert.Equal(isGood, CoopSettings.FindProblem(text) == null);

    [Fact]
    public void The_launcher_remembers_and_survives_a_damaged_file()
    {
        var path = PathOf(@"new folder\launcher.json");
        var memory = LauncherMemory.Load(path);
        memory.GameFolder = @"D:\Games\TPH";
        memory.IsUpdateCheckOff = true;
        memory.Save();
        Assert.Equal(@"D:\Games\TPH", LauncherMemory.Load(path).GameFolder);
        Assert.True(LauncherMemory.Load(path).IsUpdateCheckOff);

        File.WriteAllText(path, "{ \"gameFolder\": [");
        Assert.Null(LauncherMemory.Load(path).GameFolder);
    }
}
