using System;
using System.IO;
using System.Text;
using TphCoop.Core.Diagnostics;

namespace TphCoop.Launcher.Logic;

/// <summary>What the launcher itself did. Holds no names, addresses or folders. Failing to write is never worth stopping for.</summary>
internal static class LauncherLog
{
    private const long MaxLength = 512 * 1024;

    private static string? s_path;

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(LauncherMemory.DefaultPath)!, "launcher.log");

    /// <summary>The same switch as for the mod.</summary>
    public static bool IsVerbose { get; set; }

    /// <summary>Nothing is written before this, so tests leave no traces.</summary>
    public static void Open(string? path)
    {
        s_path = path;
        try
        {
            if (path != null && File.Exists(path) && new FileInfo(path).Length > MaxLength)
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It only gets longer.
        }
    }

    public static void Info(string source, string text) => Write("Info", source, text);

    public static void Problem(string source, string text) => Write("Error", source, text);

    /// <summary>Only written with verbose logging.</summary>
    public static void Detail(string source, string text)
    {
        if (IsVerbose)
        {
            Write("Debug", source, text);
        }
    }

    private static void Write(string level, string source, string text)
    {
        if (s_path is not { } path)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, LogLine.Format(DateTime.UtcNow, "launcher", level, source, text) + "\n", new UTF8Encoding(false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
