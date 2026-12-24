using System;
using System.IO;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

public sealed class CareersTests : TestFolder
{
    private static readonly DateTime s_now = new(2026, 12, 24, 9, 0, 0);

    [Fact]
    public void Shows_the_slots_of_the_account_that_is_signed_in()
    {
        AddCareer("111", 1, s_now);
        AddCareer("222", 3, s_now.AddDays(-3));

        Assert.Equal(new DateTime?[] { null, null, s_now.AddDays(-3) }, Careers.Find(Root, 222));
        Assert.Equal(new DateTime?[3], Careers.Find(Root, 333));
    }

    [Fact]
    public void Without_an_account_the_one_that_played_last_counts()
    {
        AddCareer("111", 1, s_now.AddDays(-9));
        AddCareer("222", 2, s_now);
        Assert.Equal(new DateTime?[] { null, s_now, null }, Careers.Find(Root, 0));
    }

    [Fact]
    public void Without_saves_every_slot_is_empty() => Assert.Equal(new DateTime?[3], Careers.Find(Path.Combine(Root, "nothing"), 0));

    [Theory]
    [InlineData(null, "New career")]
    [InlineData(0, "Played today")]
    [InlineData(1, "Yesterday")]
    [InlineData(12, "Played 12 Dec")]
    [InlineData(400, "Played Nov 2025")]
    public void Says_when_a_career_was_played(int? daysAgo, string text) =>
        Assert.Equal(text, Careers.Describe(daysAgo is { } days ? s_now.AddDays(-days) : null, s_now));

    private void AddCareer(string account, int slot, DateTime played) =>
        File.SetLastWriteTime(Write($@"{account}\Saves\Slot{slot}\career.csav"), played);
}
