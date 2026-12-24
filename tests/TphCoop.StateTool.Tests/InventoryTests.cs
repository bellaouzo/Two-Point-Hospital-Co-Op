using System;
using System.IO;
using System.Linq;
using Xunit;

namespace TphCoop.StateTool.Tests;

public class InventoryTests
{
    private static readonly InventoryRow Row = new("Money", "Hospital", "Balance", "Int32", InventoryRow.Unmarked, "");

    [Fact]
    public void Finds_fields_through_lists_and_derived_types()
    {
        var types = new[] { typeof(Hospital), typeof(Room), typeof(Part), typeof(Door), typeof(Window), typeof(Nurse), typeof(TH20.Entity) };

        var rows = new InventoryBuilder(new SaveSchema(), types, type => type == typeof(Window)).Build([typeof(Hospital)], []);

        Assert.Contains(rows, r => r is { Type: "Door", Field: "Width" });
        Assert.Contains(rows, r => r is { Type: "Nurse", Field: "Energy" });
        Assert.Contains(rows, r => r is { Type: "Room", Field: "Title", System: "Room" });
        Assert.DoesNotContain(rows, r => r.Type == "Window");
    }

    [Fact]
    public void An_update_keeps_marks_and_drops_what_is_gone()
    {
        var old = new Inventory(
            [Row with { Status = "personal", Note = "why" }, Row with { Field = "Gone" }], [new InventorySystem("Money", "M5.1", true)]);

        var updated = old.Update([Row, Row with { Field = "New" }]);

        Assert.Equal([("Balance", "personal", "why"), ("New", "unmarked", "")], updated.Rows.Select(r => (r.Field, r.Status, r.Note)));
        Assert.Equal("M5.1", Assert.Single(updated.Systems).Card);
    }

    [Fact]
    public void A_new_field_in_a_complete_system_is_a_problem()
    {
        var found = new[] { Row };

        Assert.Empty(new Inventory(found, [new InventorySystem("Money", "", false)]).FindProblems(found));
        Assert.Contains("complete", Assert.Single(new Inventory(found, [new InventorySystem("Money", "", true)]).FindProblems(found)));
    }

    [Theory]
    [InlineData("sinced", "", "unknown status")]
    [InlineData("personal", "", "needs a note")]
    [InlineData("derived", "", "needs a note")]
    public void Bad_marks_are_problems(string status, string note, string expected)
    {
        var rows = new[] { Row with { Status = status, Note = note } };

        Assert.Contains(expected, Assert.Single(new Inventory(rows, [new InventorySystem("Money", "", false)]).FindProblems(rows)));
    }

    [Fact]
    public void A_list_that_is_out_of_date_is_a_problem()
    {
        var inventory = new Inventory([Row], [new InventorySystem("Money", "", false)]);

        Assert.Equal(2, inventory.FindProblems([Row with { Field = "New" }]).Count());
    }

    [Fact]
    public void Survives_writing_and_reading()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var rows = new[] { Row with { ValueType = "Dictionary<Int32, Room>", Status = "derived", Note = "He said \"no\", twice" } };
            new Inventory(rows, [new InventorySystem("Money", "M5.1", true)]).Save(folder);

            var read = Inventory.Load(folder);

            Assert.Equal(rows, read.Rows);
            Assert.True(Assert.Single(read.Systems).IsComplete);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
