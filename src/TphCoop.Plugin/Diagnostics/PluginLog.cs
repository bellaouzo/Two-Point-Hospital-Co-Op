using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using TphCoop.Core.Diagnostics;

namespace TphCoop.Plugin.Diagnostics;

/// <summary>Log sources for each system, and the coop.log file they are written to.</summary>
internal static class PluginLog
{
    private const string Prefix = "Coop.";

    private static readonly RepeatLimiter s_limiter = new();
    private static readonly ManualLogSource s_general = For("General");

    /// <summary>Shown on every line. A test copy uses its profile name until it joins or hosts a session.</summary>
    public static string Role { get; set; } = "solo";

    public static ManualLogSource For(string system) => Logger.CreateLogSource(Prefix + system);

    /// <summary>Use this in every catch block of a patch. A fault that repeats is logged once, then only counted.</summary>
    public static void Caught(string where, Exception exception)
    {
        var count = s_limiter.Count($"{where}|{exception.GetType().FullName}|{exception.Message}");
        if (count == 1)
        {
            s_general.LogError($"{where} failed: {exception}");
        }
        else if (count > 1)
        {
            s_general.LogError($"{where} has now failed {count} times: {exception.Message}");
        }
    }

    public static void WriteTo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Logger.Listeners.Add(new FileListener(path));
    }

    /// <summary>Closes the log file. Needed before the process is ended by force.</summary>
    public static void Close()
    {
        foreach (var listener in Logger.Listeners.OfType<FileListener>().ToList())
        {
            Logger.Listeners.Remove(listener);
            listener.Dispose();
        }
    }

    private sealed class FileListener : ILogListener
    {
        private readonly TextWriter _writer;

        public FileListener(string path)
        {
            // Other programs may read the file while the game writes it.
            var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            _writer = TextWriter.Synchronized(new StreamWriter(file, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" });
        }

        public void LogEvent(object sender, LogEventArgs entry)
        {
            // The game's own log lines are already in Player.log.
            if (entry.Source is UnityLogSource || entry.Level == LogLevel.Debug)
            {
                return;
            }

            var system = entry.Source.SourceName;
            _writer.WriteLine(LogLine.Format(
                DateTime.UtcNow,
                Role,
                entry.Level.ToString(),
                system.StartsWith(Prefix, StringComparison.Ordinal) ? system.Substring(Prefix.Length) : system,
                entry.Data?.ToString() ?? ""));
        }

        public void Dispose() => _writer.Dispose();
    }
}
