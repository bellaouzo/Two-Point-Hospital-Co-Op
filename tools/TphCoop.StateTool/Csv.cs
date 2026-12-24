using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TphCoop.StateTool;

/// <summary>Small CSV reader and writer for the files in this folder. Lines that start with # are comments.</summary>
public static class Csv
{
    public static List<string[]> Read(string path, string header)
    {
        var lines = File.ReadLines(path).Where(line => line.Length > 0 && line[0] != '#').ToList();
        if (lines.Count == 0 || lines[0] != header)
        {
            throw new InvalidDataException($"{path} must start with the line '{header}'.");
        }

        var columns = header.Split(',').Length;
        return [.. lines.Skip(1).Select(line =>
        {
            var row = Split(line);
            return row.Length == columns
                ? row
                : throw new InvalidDataException($"{path} has a line with {row.Length} instead of {columns} columns: {line}");
        })];
    }

    public static void Write(string path, string header, IEnumerable<string[]> rows)
    {
        var text = new StringBuilder(header).Append('\n');
        foreach (var row in rows)
        {
            text.AppendJoin(',', row.Select(Quote)).Append('\n');
        }

        File.WriteAllText(path, text.ToString());
    }

    private static string Quote(string value) =>
        value.AsSpan().IndexOfAny(',', '"') < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";

    private static string[] Split(string line)
    {
        var values = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"' && quoted && i + 1 < line.Length && line[i + 1] == '"')
            {
                value.Append(line[i++]);
            }
            else if (line[i] == '"')
            {
                quoted = !quoted;
            }
            else if (line[i] == ',' && !quoted)
            {
                values.Add(value.ToString());
                value.Clear();
            }
            else
            {
                value.Append(line[i]);
            }
        }

        values.Add(value.ToString());
        return [.. values];
    }
}
