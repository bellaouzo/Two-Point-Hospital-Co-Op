using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TphCoop.StateTool;

/// <summary>One saved field, and what co-op does with it.</summary>
public sealed record InventoryRow(string System, string Type, string Field, string ValueType, string Status, string Note)
{
    public const string Unmarked = "unmarked";
}

/// <summary>A group of fields that one card takes care of. A complete one may not get unmarked fields again.</summary>
public sealed record InventorySystem(string Name, string Card, bool IsComplete);

/// <summary>The list of everything the game saves, which is everything that has to be the same for both players.</summary>
public sealed class Inventory
{
    public const string RowHeader = "system,type,field,value,status,note";
    public const string SystemHeader = "system,card,complete";

    private static readonly string[] Statuses = [InventoryRow.Unmarked, "synced", "derived", "personal", "dlc"];

    public Inventory(IReadOnlyList<InventoryRow> rows, IReadOnlyList<InventorySystem> systems)
    {
        Rows = rows;
        Systems = systems;
    }

    public IReadOnlyList<InventoryRow> Rows { get; }

    public IReadOnlyList<InventorySystem> Systems { get; }

    public static Inventory Load(string folder)
    {
        var (rows, systems) = Files(folder);
        return new Inventory(
            File.Exists(rows)
                ? [.. Csv.Read(rows, RowHeader).Select(r => new InventoryRow(r[0], r[1], r[2], r[3], r[4], r[5]))]
                : [],
            File.Exists(systems)
                ? [.. Csv.Read(systems, SystemHeader).Select(r => new InventorySystem(r[0], r[1], r[2] == "yes"))]
                : []);
    }

    public void Save(string folder)
    {
        var (rows, systems) = Files(folder);
        Csv.Write(rows, RowHeader, Rows.Select(r => new[] { r.System, r.Type, r.Field, r.ValueType, r.Status, r.Note }));
        Csv.Write(systems, SystemHeader, Systems.Select(s => new[] { s.Name, s.Card, s.IsComplete ? "yes" : "no" }));
    }

    /// <summary>Takes over the fields found in the game, and keeps the marks that people have made.</summary>
    public Inventory Update(IReadOnlyList<InventoryRow> found)
    {
        var known = Rows.ToDictionary(r => (r.Type, r.Field));
        var rows = found
            .Select(r => known.TryGetValue((r.Type, r.Field), out var old)
                ? r with { System = old.System, Status = old.Status, Note = old.Note }
                : r)
            .OrderBy(r => r.System, StringComparer.Ordinal)
            .ThenBy(r => r.Type, StringComparer.Ordinal)
            .ThenBy(r => r.Field, StringComparer.Ordinal)
            .ToList();

        var systems = rows.Select(r => r.System).Distinct()
            .Select(name => Systems.FirstOrDefault(s => s.Name == name) ?? new InventorySystem(name, "", false));
        return new Inventory(rows, [.. systems]);
    }

    /// <summary>Everything that must be fixed before the list can be trusted.</summary>
    public IEnumerable<string> FindProblems(IReadOnlyList<InventoryRow> found)
    {
        var listed = Rows.Select(r => (r.Type, r.Field)).ToHashSet();
        var real = found.Select(r => (r.Type, r.Field)).ToHashSet();
        var complete = Systems.Where(s => s.IsComplete).Select(s => s.Name).ToHashSet();

        foreach (var row in found.Where(r => !listed.Contains((r.Type, r.Field))))
        {
            yield return $"{row.Type}.{row.Field} is saved by the game but not listed. Run 'inventory update'.";
        }

        foreach (var row in Rows)
        {
            var name = $"{row.Type}.{row.Field}";
            if (!real.Contains((row.Type, row.Field)))
            {
                yield return $"{name} is listed but no longer saved by the game. Run 'inventory update'.";
            }

            if (!Statuses.Contains(row.Status))
            {
                yield return $"{name} has the unknown status '{row.Status}'. Use one of: {string.Join(", ", Statuses)}.";
            }

            if (row.Status == InventoryRow.Unmarked && complete.Contains(row.System))
            {
                yield return $"{name} is unmarked, but {row.System} is complete.";
            }

            if (row.Status is "derived" or "personal" && row.Note.Length == 0)
            {
                yield return $"{name} is {row.Status} and needs a note that says why.";
            }
        }

        foreach (var system in Rows.Select(r => r.System).Distinct().Except(Systems.Select(s => s.Name)))
        {
            yield return $"{system} is missing from the list of systems.";
        }
    }

    private static (string Rows, string Systems) Files(string folder) =>
        (Path.Combine(folder, "inventory.csv"), Path.Combine(folder, "systems.csv"));
}
