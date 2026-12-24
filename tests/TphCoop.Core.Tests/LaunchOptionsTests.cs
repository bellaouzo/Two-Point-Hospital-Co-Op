using System;
using TphCoop.Core.Development;
using Xunit;

namespace TphCoop.Core.Tests;

public class LaunchOptionsTests
{
    [Fact]
    public void Normal_start_uses_no_profile()
    {
        var options = LaunchOptions.Parse(["TPH.exe", "-screen-width", "1280"]);

        Assert.Null(options.Profile);
        Assert.False(options.SelfTest);
    }

    [Fact]
    public void Reads_all_options_in_any_case()
    {
        var options = LaunchOptions.Parse(["TPH.exe", "-Coop-SelfTest", "-COOP-PROFILE", "client_1"]);

        Assert.Equal("client_1", options.Profile);
        Assert.True(options.SelfTest);
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData(@"..\Two Point Studios")]
    [InlineData(@"C:\saves")]
    [InlineData("-coop-selftest")]
    [InlineData("123456789012345678901234567890123")]
    public void Refuses_names_that_are_not_plain_folder_names(string profile)
    {
        // "-coop-selftest" is a legal folder name, but here it means the profile name was forgotten.
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["TPH.exe", "-coop-profile", profile]));
    }

    [Fact]
    public void Refuses_a_missing_name()
    {
        Assert.Throws<ArgumentException>(() => LaunchOptions.Parse(["TPH.exe", "-coop-profile"]));
    }
}
