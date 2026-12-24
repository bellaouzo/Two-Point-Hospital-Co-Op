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

    [Fact]
    public void Texts_on_the_screen_can_have_spaces()
    {
        var steps = DevScript.Parse("click Join by IP address; type Address=127.0.0.1; key enter");

        Assert.Equal(new[] { "Join by IP address", "Address=127.0.0.1", "enter" }, steps.Select(s => s.Argument));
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
    [InlineData("click")]
    [InlineData("type Port")]
    [InlineData("type =1")]
    [InlineData("key space")]
    [InlineData("wait-text")]
    [InlineData("snapshot ../a")]
    [InlineData("add-patients 0")]
    [InlineData("add-patients 5000")]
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
