using System;
using System.Linq;
using TphCoop.Core.Development;
using Xunit;

namespace TphCoop.Core.Tests;

public class DevScriptTests
{
    [Fact]
    public void Reads_steps_in_order()
    {
        var steps = DevScript.Parse(" load 901 ;wait 2.5; pause;; quit ");

        Assert.Equal(new[] { "load 901", "wait 2.5", "pause", "quit" }, steps.Select(s => s.ToString()));
        Assert.Equal(2.5f, steps[1].Seconds);
    }

    [Theory]
    [InlineData("")]
    [InlineData(";")]
    [InlineData("jump")]
    [InlineData("load")]
    [InlineData("load ../901")]
    [InlineData("dump a b")]
    [InlineData("pause now")]
    [InlineData("speed 9")]
    [InlineData("wait -1")]
    [InlineData("join-with-password")]
    [InlineData("pretend nonsense")]
    [InlineData("wait NaN")]
    public void Refuses_bad_steps(string script)
    {
        Assert.Throws<ArgumentException>(() => DevScript.Parse(script));
    }

    [Fact]
    public void A_script_never_runs_without_a_test_profile()
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(new[] { "TPH.exe", "-coop-run", "load 901" }));

        var options = LaunchOptions.Parse(new[] { "TPH.exe", "-coop-run", "load 901", "-coop-profile", "host" });
        Assert.Single(options.Script);
    }
}
