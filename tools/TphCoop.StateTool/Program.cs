using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TphCoop.StateTool;

internal static class Program
{
    private const string Usage = """
        Usage: scripts\state.ps1 <command>

          inventory                  Show how many saved fields are marked, and check the list
          inventory update           Add new fields to the list and remove old ones. Marks are kept
          verify <save>...           Check that real saves match what this tool expects
          diff <left> <right>        Compare two saves of the same hospital or career
               --players             The saves are from the host and the client, so skip personal fields
               --all                 Show allowed differences too

        A save is a .sav file, a .csav file, or a .json dump.
        """;

    private static int Main(string[] arguments)
    {
        try
        {
            return arguments switch
            {
                ["inventory"] => ShowInventory(update: false),
                ["inventory", "update"] => ShowInventory(update: true),
                ["verify", _, ..] => Verify(arguments[1..]),
                ["diff", var left, var right, .. var options] when !options.Except(["--players", "--all"]).Any() =>
                    Diff(left, right, options.Contains("--players"), options.Contains("--all")),
                _ => ShowUsage(),
            };
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }

    private static int ShowUsage()
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    private static int ShowInventory(bool update)
    {
        using var game = OpenGame();
        var found = FindFields(game);
        var inventory = Inventory.Load(DataFolder);
        if (update)
        {
            inventory = inventory.Update(found);
            inventory.Save(DataFolder);
        }

        Console.WriteLine($"{"System",-34}{"Card",-8}{"Fields",7}{"Marked",8}");
        foreach (var system in inventory.Systems)
        {
            var rows = inventory.Rows.Where(r => r.System == system.Name).ToList();
            var marked = rows.Count(r => r.Status != InventoryRow.Unmarked);
            Console.WriteLine($"{system.Name,-34}{system.Card,-8}{rows.Count,7}{marked,8}{(system.IsComplete ? "  complete" : "")}");
        }

        Console.WriteLine($"{"Total",-42}{inventory.Rows.Count,7}{inventory.Rows.Count(r => r.Status != InventoryRow.Unmarked),8}");

        var problems = inventory.FindProblems(found).ToList();
        problems.ForEach(problem => Console.Error.WriteLine("PROBLEM: " + problem));
        return problems.Count == 0 ? 0 : 1;
    }

    private static int Verify(string[] paths)
    {
        using var game = OpenGame();
        var schema = new SaveSchema();
        var listed = FindFields(game).Select(r => (r.Type, r.Field)).ToHashSet();
        var failed = false;
        foreach (var path in paths)
        {
            var save = Open(game, schema, path);
            var unlisted = save.ObjectTypes.Where(type => !type.Short().EndsWith("SaveData")).SelectMany(schema.Members)
                .Select(m => (m.Owner.IsGenericType ? m.Owner.GetGenericTypeDefinition() : m.Owner, m.Name))
                .Select(m => (m.Item1.Short(), m.Name)).Distinct().Where(m => !listed.Contains(m))
                .Select(m => $"{m.Item1}.{m.Name} is saved but missing from the inventory");
            var problems = save.Problems.Concat(unlisted).ToList();
            Console.WriteLine($"{path}: {save.ObjectTypes.Count()} types, {problems.Count} problems");
            problems.ForEach(problem => Console.WriteLine("  " + problem));
            failed |= problems.Count > 0;
        }

        return failed ? 1 : 0;
    }

    private static int Diff(string left, string right, bool players, bool all)
    {
        using var game = OpenGame();
        var schema = new SaveSchema();
        var inventory = Inventory.Load(DataFolder);
        var allowed = AllowedDifferences.Load(Path.Combine(DataFolder, "allowed-differences.csv"));
        var personal = inventory.Rows.Where(r => players && r.Status == "personal").Select(r => (r.Type, r.Field)).ToHashSet();

        var differences = StateDiff.Compare(
            Open(game, schema, left),
            Open(game, schema, right),
            schema,
            d => !all && (allowed.Contains(d) || personal.Contains((d.Owner, d.Field))));

        var systems = inventory.Rows.ToDictionary(r => (r.Type, r.Field), r => r.System);
        foreach (var system in differences.GroupBy(d => systems.GetValueOrDefault((d.Owner, d.Field), "Other")).OrderBy(g => g.Key))
        {
            Console.WriteLine($"{system.Key} ({system.Count()})");
            foreach (var field in system.GroupBy(d => (d.Owner, d.Field, d.IsOrderOnly)))
            {
                var order = field.Key.IsOrderOnly ? ", only the order" : "";
                Console.WriteLine($"  {field.Key.Owner}.{field.Key.Field} ({field.Count()}{order})");
                foreach (var difference in field.Take(3))
                {
                    Console.WriteLine($"    {difference.Where}: {difference.Left} | {difference.Right}");
                }
            }
        }

        Console.WriteLine(differences.Count == 0 ? "No unexplained differences." : $"{differences.Count} differences.");
        return differences.Count == 0 ? 0 : 1;
    }

    private static IReadOnlyList<InventoryRow> FindFields(GameAssemblies game)
    {
        var assets = Names("asset-types.txt");
        var alsoSaved = Names("also-saved.txt");
        var neverSaved = Csv.Read(Path.Combine(DataFolder, "never-saved.csv"), "type,reason").Select(r => r[0]).ToHashSet();

        // Entity components are listed as assets, because items use them as templates, but entities save their own copies.
        // A struct is always written out in full.
        bool IsAsset(Type type) => assets.Contains(type.FullName ?? "") && !alsoSaved.Contains(type.FullName ?? "") &&
            !type.IsValueType && !type.DerivesFrom("TH20.EntityComponent");
        bool IsSkipped(Type type) => IsAsset(type) || type.SelfAndBases().Any(t => neverSaved.Contains(t.FullName ?? ""));

        // Behaviour trees keep their variables in fields of type object.
        var variables = game.Types.Where(t => t.Namespace == "TH20.BT_Types" && !t.ContainsGenericParameters && !t.IsNested);
        return new InventoryBuilder(new SaveSchema(), game.Types, IsSkipped)
            .Build([game.Find("TH20.Level")!, game.Find("TH20.Metagame")!], [.. variables]);
    }

    private static HashSet<string> Names(string file) =>
        [.. File.ReadLines(Path.Combine(DataFolder, file)).Where(line => line.Length > 0 && line[0] != '#')];

    private static TypedSave Open(GameAssemblies game, SaveSchema schema, string path)
    {
        var document = SaveDocument.Load(path);
        var root = document.Root["Metagame"] != null ? "TH20.MetagameSaveData" : "TH20.SaveData";
        return new TypedSave(document, game.Find(root)!, game.Find, schema);
    }

    private static GameAssemblies OpenGame() => new(GameAssemblies.FindManagedFolder(AppContext.BaseDirectory));

    /// <summary>The lists are kept in the repo, next to the source of this tool.</summary>
    private static string DataFolder
    {
        get
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                var data = Path.Combine(folder.FullName, "tools", "state");
                if (Directory.Exists(data))
                {
                    return data;
                }
            }

            throw new DirectoryNotFoundException("The folder tools\\state was not found.");
        }
    }
}
