using System;
using System.Globalization;

namespace TphCoop.Core.Diagnostics;

/// <summary>The layout of coop.log. Every entry starts with a sortable UTC time, so two logs can be merged.</summary>
public static class LogLine
{
    public static string Format(DateTime utc, string role, string level, string system, string message)
    {
        var time = utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        // Further lines are indented, so they are never mistaken for the start of an entry.
        var text = message.Replace("\r\n", "\n").TrimEnd('\n').Replace("\n", "\n    ");
        return $"{time} {role,-6} {level,-7} [{system}] {text}";
    }
}
