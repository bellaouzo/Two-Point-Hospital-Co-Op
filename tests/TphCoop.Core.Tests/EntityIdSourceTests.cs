using System;
using System.Collections.Generic;
using TphCoop.Core.Sync;
using Xunit;

namespace TphCoop.Core.Tests;

public class EntityIdSourceTests
{
    private readonly EntityIdSource _ids = new();

    [Fact]
    public void Own_things_get_local_ids()
    {
        var first = _ids.Next();

        Assert.True(EntityIdSource.IsLocal(first));
        Assert.Equal(first + 1, _ids.Next());
    }

    [Fact]
    public void Things_of_the_host_get_its_ids_in_order()
    {
        var made = new List<int>();
        _ids.Create(new[] { 8, 5 }, () => made.AddRange(new[] { _ids.Next(), _ids.Next() }));

        Assert.Equal(new[] { 8, 5 }, made);
        Assert.True(EntityIdSource.IsLocal(_ids.Next()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Another_number_of_things_is_a_mistake(int made)
    {
        Assert.Throws<InvalidOperationException>(() => _ids.Create(new[] { 8 }, () =>
        {
            for (var i = 0; i < made; i++)
            {
                _ids.Next();
            }
        }));

        Assert.True(EntityIdSource.IsLocal(_ids.Next()));
    }

    [Fact]
    public void A_failure_does_not_leave_ids_behind()
    {
        Assert.Throws<TimeoutException>(() => _ids.Create(new[] { 8 }, () => throw new TimeoutException()));

        Assert.True(EntityIdSource.IsLocal(_ids.Next()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(EntityIdSource.FirstLocal)]
    public void Impossible_ids_are_refused(int id) =>
        Assert.Throws<ArgumentException>(() => _ids.Create(new[] { id }, () => _ids.Next()));
}
