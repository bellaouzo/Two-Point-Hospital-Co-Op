using System.IO;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class GameStartTests : TestFolder
{
    private Steam MakeSteam()
    {
        Write("steam.exe");
        Write(@"steamapps\appmanifest_535930.acf", "\"AppState\" { \"installdir\" \"TwoPointHospital\" }");
        return new Steam(new[] { Root });
    }

    [Theory]
    [InlineData(true, "-applaunch 535930 --doorstop-enabled true")]
    [InlineData(false, "-applaunch 535930")]
    public void A_Steam_copy_is_started_by_Steam(bool withCoop, string arguments)
    {
        var start = GameStart.Plan(PathOf(@"steamapps\common\TwoPointHospital"), withCoop, MakeSteam());
        Assert.Equal(PathOf("steam.exe"), start.Program);
        Assert.Equal(arguments, start.Arguments);
        Assert.True(start.IsThroughSteam);
    }

    [Theory]
    [InlineData(true, "--doorstop-enabled true")]
    [InlineData(false, "")]
    public void Any_other_copy_is_started_directly(bool withCoop, string arguments)
    {
        var start = GameStart.Plan(@"D:\Games\TPH", withCoop, MakeSteam());
        Assert.Equal(@"D:\Games\TPH\TPH.exe", start.Program);
        Assert.Equal(@"D:\Games\TPH", start.WorkingFolder);
        Assert.Equal(arguments, start.Arguments);
        Assert.False(start.IsThroughSteam);
    }

    [Fact]
    public void Without_steam_exe_the_game_is_started_directly()
    {
        var steam = MakeSteam();
        File.Delete(PathOf("steam.exe"));
        Assert.False(GameStart.Plan(PathOf(@"steamapps\common\TwoPointHospital"), true, steam).IsThroughSteam);
    }
}
