using Xunit;

namespace TphCoop.Core.Tests;

public class GameBuildTests
{
    [Fact]
    public void The_supported_build_is_accepted()
    {
        Assert.Null(GameBuild.FindProblem(GameBuild.SupportedVersion + "\r\n", GameBuild.SupportedCodeHash.ToUpperInvariant()));
    }

    [Theory]
    [InlineData("1.30.0+2023-01-01.1", "1.30.0")]
    [InlineData("", "unknown")]
    public void Another_version_is_refused_and_named(string version, string named)
    {
        var problem = GameBuild.FindProblem(version, GameBuild.SupportedCodeHash);

        Assert.Contains(named, problem);
        Assert.Contains(GameBuild.SupportedVersion, problem);
    }

    [Fact]
    public void Changed_code_is_refused_even_with_the_right_version()
    {
        Assert.Contains("code is different", GameBuild.FindProblem(GameBuild.SupportedVersion, new string('0', 64)));
    }
}
