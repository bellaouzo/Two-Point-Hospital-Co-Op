using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace TphCoop.StateTool.Tests;

public class StateDiffTests
{
    [Fact]
    public void Identical_saves_have_no_differences()
    {
        Assert.Empty(Diff(Hospital(), Hospital()));
    }

    [Fact]
    public void Object_numbers_and_the_order_of_sets_mean_nothing()
    {
        Assert.Empty(Diff(
            Hospital(unlocked: """["a","b"]""", names: Names((1, "x"), (2, "y")), first: """{"$id":"4","Title":"GP"}""", second: """{"$ref":"4"}"""),
            Hospital(unlocked: """["b","a"]""", names: Names((2, "y"), (1, "x")), first: """{"$id":"77","Title":"GP"}""", second: """{"$ref":"77"}""")));
    }

    [Fact]
    public void The_place_where_an_object_is_written_means_nothing()
    {
        // The same room in both fields, but the other field holds it.
        Assert.Empty(Diff(
            Hospital(first: """{"$id":"4","Title":"GP"}""", second: """{"$ref":"4"}"""),
            """{"Second":{"$id":"9","Title":"GP"},"First":{"$ref":"9"},"Balance":5,"People":[],"Unlocked":[],"Names":[],"Parts":[]}"""));
    }

    [Fact]
    public void Two_equal_objects_are_not_one_shared_object()
    {
        var difference = Assert.Single(Diff(
            Hospital(first: """{"$id":"4","Title":"GP"}""", second: """{"$ref":"4"}"""),
            Hospital(first: """{"Title":"GP"}""", second: """{"Title":"GP"}""")));

        Assert.Equal("Second", difference.Field);
    }

    [Fact]
    public void A_changed_value_names_its_owner_and_entity()
    {
        var difference = Assert.Single(Diff(Hospital(people: $"[{Nurse(7, 1)},{Nurse(8, 2)}]"), Hospital(people: $"[{Nurse(7, 1)},{Nurse(8, 9)}]")));

        Assert.Equal(("Nurse", "Energy", "Nurse #8.Energy", "2", "9"),
            (difference.Owner, difference.Field, difference.Where, difference.Left, difference.Right));
    }

    [Fact]
    public void A_missing_entity_does_not_disturb_the_others()
    {
        var difference = Assert.Single(Diff(Hospital(people: $"[{Nurse(7, 1)},{Nurse(8, 2)}]"), Hospital(people: $"[{Nurse(8, 2)}]")));

        Assert.Equal(("People[#7]", "missing"), (difference.Where, difference.Right));
    }

    [Fact]
    public void A_list_in_another_order_is_reported_once()
    {
        var difference = Assert.Single(Diff(Hospital(people: $"[{Nurse(7, 1)},{Nurse(8, 2)}]"), Hospital(people: $"[{Nurse(8, 2)},{Nurse(7, 1)}]")));

        Assert.True(difference.IsOrderOnly);
    }

    [Fact]
    public void Different_kinds_of_objects_are_matched_by_kind()
    {
        const string door = """{"$type":"Door","Width":2}""";
        const string window = """{"$type":"Window","Panes":4}""";

        var difference = Assert.Single(Diff(Hospital(parts: $"[{door},{window}]"), Hospital(parts: $"[{window}]")));

        Assert.Equal("Parts[Door]", difference.Where);
    }

    [Fact]
    public void Allowed_fields_are_skipped_but_nothing_else_is()
    {
        var allowed = new AllowedDifferences([["Hospital", "Balance", "", "why"], ["Hospital", "Parts", "Door", "why"]]);
        const string door = """{"$type":"Door","Width":2}""";

        Assert.Empty(Diff(Hospital(balance: 1, parts: $"[{door}]"), Hospital(balance: 2), allowed));

        // The door may be missing, but it may not be different.
        Assert.Single(Diff(Hospital(parts: $"[{door}]"), Hospital(parts: """[{"$type":"Door","Width":3}]"""), allowed));
    }

    [Fact]
    public void An_allowed_difference_needs_a_reason()
    {
        Assert.Throws<InvalidDataException>(() => new AllowedDifferences([["Hospital", "Balance", "", " "]]));
    }

    [Fact]
    public void Fields_that_do_not_fit_the_rules_are_reported()
    {
        var save = Read("""{"Balance":1,"Surprise":2}""");

        Assert.Contains("Hospital.Surprise is in the save but not expected", save.Problems);
        Assert.Contains("Hospital.People is expected but not in the save", save.Problems);
    }

    private static string Nurse(int id, int energy) => $$"""{"$type":"Nurse","_ID":{{id}},"Components":[],"Energy":{{energy}}}""";

    private static string Names(params (int Key, string Value)[] entries) =>
        $"[{string.Join(",", entries.Select(e => $$"""{"Key":{{e.Key}},"Value":"{{e.Value}}"}"""))}]";

    private static string Hospital(
        int balance = 5, string people = "[]", string unlocked = "[]", string names = "[]",
        string first = "null", string second = "null", string parts = "[]") =>
        $$"""{"Balance":{{balance}},"People":{{people}},"Unlocked":{{unlocked}},"Names":{{names}},"First":{{first}},"Second":{{second}},"Parts":{{parts}}}""";

    private static IReadOnlyList<Difference> Diff(string left, string right, AllowedDifferences? allowed = null)
    {
        TypedSave first = Read(left), second = Read(right);
        Assert.Empty(first.Problems);
        Assert.Empty(second.Problems);
        return StateDiff.Compare(first, second, new SaveSchema(), d => allowed?.Contains(d) == true);
    }

    private static TypedSave Read(string json) => new(
        SaveDocument.FromJson(json),
        typeof(Hospital),
        name => Type.GetType($"TphCoop.StateTool.Tests.{name}"),
        new SaveSchema());
}
