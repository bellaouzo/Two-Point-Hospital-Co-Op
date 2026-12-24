using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TphCoop.StateTool;

/// <summary>The reviewed list of differences that are expected, each with a reason.</summary>
public sealed class AllowedDifferences
{
    public const string Header = "type,field,item,reason";

    private readonly HashSet<(string Type, string Field)> _fields = [];
    private readonly HashSet<(string Type, string Field, string Item)> _items = [];

    public AllowedDifferences(IEnumerable<string[]> rows)
    {
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row[3]))
            {
                throw new InvalidDataException($"The allowed difference {row[0]}.{row[1]} needs a reason.");
            }

            if (row[2].Length == 0)
            {
                _fields.Add((row[0], row[1]));
            }
            else
            {
                _items.Add((row[0], row[1], row[2]));
            }
        }
    }

    public static AllowedDifferences Load(string path) => new(Csv.Read(path, Header));

    public bool Contains(Difference difference)
    {
        if (_fields.Contains((difference.Owner, difference.Field)))
        {
            return true;
        }

        // Only an item that is there on one side and not on the other. The rest of the list is still compared.
        if (difference.Left != "missing" && difference.Right != "missing")
        {
            return false;
        }

        var start = difference.Where.LastIndexOf('[');
        return start >= 0 && difference.Where.EndsWith(']') &&
            _items.Contains((difference.Owner, difference.Field, difference.Where[(start + 1)..^1]));
    }
}
