using System.IO;
using System.Linq;
using TphCoop.Core;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public class GameFolderTests : GameTest
{
    private GameProblem Problem(string? version = null)
    {
        if (version != null)
        {
            Write("version.txt", version);
        }

        return GameFolder.Check(Root).Problem;
    }

    [Fact]
    public void A_folder_without_the_game_is_refused()
    {
        File.Delete(PathOf("TPH.exe"));
        Assert.Equal(GameProblem.NoGame, Problem());
        Assert.Equal(GameProblem.NoGame, GameFolder.Check(PathOf("nowhere")).Problem);
    }

    [Theory]
    [InlineData("1.28.61+2021-11-10.1000", GameProblem.OlderVersion)]
    [InlineData("1.29.52+2022-01-01.1000", GameProblem.OlderVersion)]
    [InlineData("1.29.52+2023-01-01.1000", GameProblem.NewerVersion)]
    [InlineData("1.30.0+2023-01-01.1000", GameProblem.NewerVersion)]
    [InlineData("1.100.0", GameProblem.NewerVersion)]
    [InlineData("", GameProblem.UnknownVersion)]
    [InlineData("what", GameProblem.UnknownVersion)]
    public void Another_version_is_refused(string version, object problem) => Assert.Equal(problem, Problem(version));

    [Fact]
    public void A_missing_version_file_is_an_unknown_version()
    {
        File.Delete(PathOf("version.txt"));
        Assert.Equal(GameProblem.UnknownVersion, Problem());
    }

    [Fact]
    public void Changed_code_is_refused() => Assert.Equal(GameProblem.ChangedFiles, Problem());

    [Fact]
    public void Missing_code_is_refused()
    {
        File.Delete(PathOf(@"TPH_Data\Managed\Assembly-CSharp.dll"));
        Assert.Equal(GameProblem.Unreadable, Problem());
    }

    [Fact]
    public void Every_problem_has_a_text()
    {
        foreach (var version in new[] { "1.0", "2.0", "", GameBuild.SupportedVersion })
        {
            Problem(version);
            var trouble = Trouble.ForGame(GameFolder.Check(Root));
            Assert.NotNull(trouble);
            Assert.NotEqual(TroubleAction.None, trouble!.Primary.Action);
        }
    }

    [RealGameFact]
    public void The_real_game_is_accepted_and_comes_back_unchanged()
    {
        File.Copy(RealGameFactAttribute.GameCode, PathOf(@"TPH_Data\Managed\Assembly-CSharp.dll"), true);
        var before = List();
        var game = GameFolder.Check(Root);
        Assert.Equal(GameProblem.None, game.Problem);
        Assert.Equal("1.29.52", game.Version);

        var bundle = Bundle.Load();
        Installer(bundle).Install(Root);
        Assert.Equal(InstallState.Ready, State(bundle));
        Assert.Equal(GameProblem.None, GameFolder.Check(Root).Problem);
        Assert.Contains("enabled = false", File.ReadAllLines(PathOf("doorstop_config.ini")));
        Assert.True(before.All(List().Contains));

        new CoopSettings().Save(Root);
        Installer(bundle).Remove(Root, deleteSettings: true);
        Assert.Equal(before, List());
    }
}
