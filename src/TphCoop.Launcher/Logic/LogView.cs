using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace TphCoop.Launcher.Logic;

internal enum LogKind
{
    Coop,
    Launcher,
    Loader,
    Game,
}

/// <summary>One entry of a log. Long ones have several lines.</summary>
internal sealed class LogEntry(string time, string level, string source, string text)
{
    public string Time { get; } = time;

    public string Level { get; } = level;

    public string Source { get; } = source;

    public string Text { get; } = text;

    public bool IsError => Level is "Error" or "Fatal";

    public bool IsProblem => IsError || Level == "Warning";

    /// <summary>Only there because of verbose logging.</summary>
    public bool IsDetail => Level == "Debug";

    /// <summary>For copying, and for a screen reader, which cannot see the colours.</summary>
    public override string ToString() =>
        string.Join(" ", new[] { Time, IsProblem ? Level : "", Source.Length > 0 ? $"[{Source}]" : "", Text }.Where(part => part.Length > 0));
}

/// <summary>The entries of one log, for the Logs page. Follows the file.</summary>
internal sealed class LogView(LogKind kind, string path)
{
    private const int MaxEntries = 5000;

    // coop.log and launcher.log: 2026-12-24T09:13:39.245Z client Info    [Startup] Main menu reached
    private static readonly Regex s_ours = new(@"^(?<time>\d{4}-\d\d-\d\dT[\d:.]+Z) +\S+ +(?<level>\w+) +\[(?<source>[\w ]+)\] (?<text>.*)$");

    // The mod loader: [Info   :   BepInEx] Loading [Two Point Hospital Co-op 0.1.0]
    private static readonly Regex s_loader = new(@"^\[(?<level>\w+) *: *(?<source>[^\]]+)\] (?<text>.*)$");

    // The game writes no level, but its errors look like this.
    private static readonly Regex s_gameError = new(@"^(\w+\.)*\w*(Exception|Error)\b(:|$)");

    private readonly LogTail _tail = new(path);

    public LogKind Kind { get; } = kind;

    public ObservableCollection<LogEntry> Entries { get; } = new();

    public static string PathOf(LogKind kind, string gameFolder) => kind switch
    {
        LogKind.Coop => Path.Combine(gameFolder, CoopLog.RelativePath),
        LogKind.Launcher => LauncherLog.DefaultPath,
        LogKind.Loader => Path.Combine(gameFolder, SafePath.LoaderFolder, "LogOutput.log"),
        _ => BugReport.DefaultPlayerLog,
    };

    /// <summary>Adds what is new. Returns false when there was nothing.</summary>
    public bool Refresh()
    {
        var text = _tail.Read();
        if (_tail.IsNewFile)
        {
            Entries.Clear();
        }

        foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0))
        {
            Add(line);
        }

        while (Entries.Count > MaxEntries)
        {
            Entries.RemoveAt(0);
        }

        return text.Length > 0 || _tail.IsNewFile;
    }

    /// <summary>Empties the file. The program that writes to it has to be closed.</summary>
    /// <exception cref="IOException">Another program uses the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder does not allow it.</exception>
    public void Clear()
    {
        if (File.Exists(path))
        {
            using var file = new FileStream(path, FileMode.Truncate, FileAccess.Write, FileShare.ReadWrite);
        }

        Refresh();
    }

    private void Add(string line)
    {
        if (Kind == LogKind.Game)
        {
            Entries.Add(new LogEntry("", s_gameError.IsMatch(line) ? "Error" : "", "", line));
            return;
        }

        var match = (Kind == LogKind.Loader ? s_loader : s_ours).Match(line);
        if (match.Success)
        {
            Entries.Add(new LogEntry(
                LocalTime(match.Groups["time"].Value), match.Groups["level"].Value, match.Groups["source"].Value.Trim(), match.Groups["text"].Value));
        }
        else if (Entries.Count > 0)
        {
            // The next line of a long entry, such as an error with all its details.
            var last = Entries[Entries.Count - 1];
            Entries[Entries.Count - 1] = new LogEntry(last.Time, last.Level, last.Source, last.Text + "\n" + line);
        }
    }

    private static string LocalTime(string utc) =>
        DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
            ? time.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            : "";
}
