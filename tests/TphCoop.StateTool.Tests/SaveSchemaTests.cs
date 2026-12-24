using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TphCoop.StateTool.Tests;

public class SaveSchemaTests
{
    private readonly SaveSchema _schema = new();

    [Fact]
    public void Saves_the_same_members_as_the_game()
    {
        var names = _schema.Members(typeof(Rules)).Select(m => m.Name).Order();

        Assert.Equal(new[] { "Auto", "Plain", "_private", "renamed" }.Order(), names);
    }

    [Fact]
    public void A_name_used_twice_belongs_to_the_base_class()
    {
        var members = _schema.Members(typeof(DerivedRules));

        Assert.Equal(typeof(Rules), members.Single(m => m.Name == "_private").Owner);
        Assert.Equal(typeof(DerivedRules), members.Single(m => m.Name == "Extra").Owner);
    }

    [Fact]
    public void Knows_the_shape_of_each_kind_of_value()
    {
        Assert.Equal(SaveShape.Value, _schema.Shape(typeof(string)));
        Assert.Equal(SaveShape.Value, _schema.Shape(typeof(int[,])));
        Assert.Equal(SaveShape.List, _schema.Shape(typeof(int[])));
        Assert.Equal(SaveShape.List, _schema.Shape(typeof(Queue<int>)));
        Assert.Equal(SaveShape.Set, _schema.Shape(typeof(HashSet<int>)));
        Assert.Equal(SaveShape.Dictionary, _schema.Shape(typeof(Dictionary<int, int>)));
        Assert.Equal(SaveShape.Pair, _schema.Shape(typeof(KeyValuePair<int, int>)));
        Assert.Equal(SaveShape.Object, _schema.Shape(typeof(Room)));
    }
}
