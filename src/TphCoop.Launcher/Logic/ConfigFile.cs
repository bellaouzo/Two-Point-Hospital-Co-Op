using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TphCoop.Launcher.Logic;

/// <summary>
/// Changes single values in a settings file of the mod loader. Comments, order and unknown settings stay as they are,
/// because the mod and the player write to the same file.
/// </summary>
internal sealed class ConfigFile
{
    private readonly List<string> _lines;

    private ConfigFile(List<string> lines) => _lines = lines;

    /// <summary>A missing file counts as an empty one.</summary>
    public static ConfigFile Load(string path) =>
        new(File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>());

    internal static ConfigFile Parse(string text) => new(text.Replace("\r\n", "\n").Split('\n').ToList());

    /// <summary>Returns the value, or null when it is not in the file.</summary>
    public string? Get(string section, string key)
    {
        var line = Find(section, key, out _);
        return line < 0 ? null : Unescape(_lines[line].Substring(_lines[line].IndexOf('=') + 1).Trim());
    }

    public void Set(string section, string key, string value, string description, string type, string defaultValue)
    {
        var text = $"{key} = {Escape(value)}";
        var line = Find(section, key, out var end);
        if (line >= 0)
        {
            _lines[line] = text;
            return;
        }

        var added = new List<string> { $"## {description}", $"# Setting type: {type}", $"# Default value: {defaultValue}", text, "" };
        if (end < 0)
        {
            TrimEnd();
            if (_lines.Count > 0)
            {
                _lines.Add("");
            }

            _lines.Add($"[{section}]");
            _lines.Add("");
            _lines.AddRange(added);
            return;
        }

        if (_lines[end - 1].Trim().Length > 0)
        {
            added.Insert(0, "");
        }

        _lines.InsertRange(end, added);
    }

    public void Save(string path)
    {
        TrimEnd();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // The mod loader writes the same kind of file: UTF-8 without a mark, Windows line ends.
        var temporary = path + ".new";
        File.WriteAllText(temporary, ToString(), new UTF8Encoding(false));
        if (File.Exists(path))
        {
            File.Replace(temporary, path, null);
        }
        else
        {
            File.Move(temporary, path);
        }
    }

    public override string ToString() => string.Concat(_lines.Select(line => line + "\r\n"));

    /// <summary>
    /// Finds the line with the setting. Returns -1 without one, and then "end" is the place to add it, or -1 without the section.
    /// </summary>
    private int Find(string section, string key, out int end)
    {
        end = -1;
        var found = -1;
        var current = "";
        for (var i = 0; i < _lines.Count; i++)
        {
            var line = _lines[i].Trim();
            if (line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                current = line.Substring(1, line.Length - 2);
            }
            else if (current == section && line.IndexOf('=') is var equals && equals >= 0 && line.Substring(0, equals).Trim() == key)
            {
                // The mod loader uses the last one when a setting is there twice.
                found = i;
            }

            if (current == section)
            {
                end = i + 1;
            }
        }

        return found;
    }

    private void TrimEnd()
    {
        while (_lines.Count > 0 && _lines[_lines.Count - 1].Trim().Length == 0)
        {
            _lines.RemoveAt(_lines.Count - 1);
        }
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("'", "\\'");

    private static string Unescape(string value)
    {
        var result = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 1 < value.Length && value[i + 1] is '\\' or '"' or '\'')
            {
                i++;
            }

            result.Append(value[i]);
        }

        return result.ToString();
    }
}
