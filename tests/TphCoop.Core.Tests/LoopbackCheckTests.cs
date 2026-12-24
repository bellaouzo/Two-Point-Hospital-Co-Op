using System;
using TphCoop.Core.Development;
using Xunit;

namespace TphCoop.Core.Tests;

public class LoopbackCheckTests
{
    [Fact]
    public void Network_library_can_talk_to_itself()
    {
        Assert.True(LoopbackCheck.Run(TimeSpan.FromSeconds(5)));
    }
}
