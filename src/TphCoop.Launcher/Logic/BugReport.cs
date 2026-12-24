using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using TphCoop.Core;

namespace TphCoop.Launcher.Logic;

/// <summary>Collects the logs in a .zip file, without names, addresses and passwords. Nothing is sent anywhere.</summary>
internal sealed class BugReport(IReadOnlyList<string> logs, string facts, Scrubber scrubber)
{
    public const string FileName = "coop-report";

    // The end of a log tells what went wrong. The start tells the versions.
    private const int StartLength = 256 * 1024;
    private const int EndLength = 4 * 1024 * 1024;

    private const string About =
        "This report was made by the co-op launcher on this PC. It was not sent anywhere.\r\n\r\n" +
        "facts.txt         versions, and which co-op files are in place\r\n" +
        "coop.log          what the co-op mod did in the last game\r\n" +
        "LogOutput.log     what the mod loader did in the last game\r\n" +
        "Player.log        what the game itself did in the last game\r\n" +
        "launcher.log      what the launcher did\r\n\r\n" +
        "The launcher replaced your Windows name, player name, Steam numbers, internet addresses and co-op password.\r\n" +
        "A log can hold things it does not know, such as the name of a hospital. Have a look before you share it.\r\n";

    /// <summary>The game's own log. Unity writes it, also without the mod.</summary>
    public static string DefaultPlayerLog => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Two Point Studios", "Two Point Hospital", "Player.log");

    /// <summary>Writes the report into the folder and returns its path. Never replaces an older report.</summary>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder does not allow it.</exception>
    public string Save(string folder)
    {
        var path = Path.Combine(folder, FileName + ".zip");
        for (var number = 2; File.Exists(path); number++)
        {
            path = Path.Combine(folder, $"{FileName}-{number}.zip");
        }

        try
        {
            using var file = new FileStream(path, FileMode.CreateNew);
            using var archive = new ZipArchive(file, ZipArchiveMode.Create);
            Add(archive, "what-is-inside.txt", About);
            Add(archive, "facts.txt", scrubber.Clean(facts));
            foreach (var log in logs)
            {
                Add(archive, Path.GetFileName(log), scrubber.Clean(ReadLog(log)));
            }
        }
        catch
        {
            TryDelete(path);
            throw;
        }

        return path;
    }

    /// <summary>The logs that belong into a report. Some may not exist.</summary>
    public static IReadOnlyList<string> FindLogs(string? gameFolder)
    {
        var logs = new List<string>();
        if (gameFolder != null)
        {
            logs.Add(Path.Combine(gameFolder, CoopLog.RelativePath));
            logs.Add(Path.Combine(gameFolder, SafePath.LoaderFolder, "LogOutput.log"));
        }

        logs.Add(DefaultPlayerLog);
        logs.Add(LauncherLog.DefaultPath);
        return logs;
    }

    private static void Add(ZipArchive archive, string name, string text)
    {
        using var stream = archive.CreateEntry(name).Open();
        var bytes = new UTF8Encoding(false).GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string ReadLog(string path)
    {
        try
        {
            // The game may still be writing to it.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length <= StartLength + EndLength)
            {
                return ReadPart(file, (int)file.Length);
            }

            var start = ReadPart(file, StartLength);
            file.Seek(-EndLength, SeekOrigin.End);
            var end = ReadPart(file, EndLength);

            // Whole lines only. Half an address or name would not be recognised.
            start = start.Substring(0, Math.Max(0, start.LastIndexOf('\n')));
            end = end.Substring(end.IndexOf('\n') + 1);
            return $"{start}\n\n[The launcher left out the middle of this log.]\n\n{end}";
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return "This log does not exist.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "The launcher could not read this log.";
        }
    }

    private static string ReadPart(Stream stream, int length)
    {
        var bytes = new byte[length];
        var count = 0;
        for (int read; count < length && (read = stream.Read(bytes, count, length - count)) > 0;)
        {
            count += read;
        }

        return Encoding.UTF8.GetString(bytes, 0, count);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The first error matters more.
        }
    }

    /// <summary>The text of facts.txt.</summary>
    public static string DescribeFacts(GameFolder? game, InstallStatus? install, Bundle bundle, CoopSettings? settings, bool isSteamCopy, bool isSteamRunning)
    {
        var text = new StringBuilder();
        void Line(string name, object? value) => text.Append(name).Append(": ").Append(value).Append("\r\n");

        Line("Made (UTC)", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        Line("Launcher", ModInfo.Version);
        Line("Brings", $"co-op {bundle.Version}, BepInEx {bundle.LoaderVersion.Replace('.', '-')}");
        Line("Windows", $"{Environment.OSVersion.Version.Major}, build {Environment.OSVersion.Version.Build}");
        Line("Game version", game == null ? "no game found" : game.Version.Length > 0 ? game.Version : "unknown");
        Line("Game check", game?.Problem.ToString() ?? "none");
        Line("Game folder", game?.FolderPath ?? "none");
        Line("Steam copy", isSteamCopy ? "yes" : "no");
        Line("Steam running", isSteamRunning ? "yes" : "no");
        Line("Co-op installed", install is { IsInstalled: true } ? install.Version : "no");
        Line("Co-op state", install?.State.ToString() ?? "none");
        Line("Damaged files", install == null || install.Damaged.Count == 0 ? "none" : string.Join(", ", install.Damaged));
        Line("Other mods", install == null || install.OtherMods.Count == 0 ? "none" : string.Join(", ", install.OtherMods));
        if (settings != null)
        {
            Line("Setting SkipIntro", settings.SkipIntro);
            Line("Setting Verbose", settings.IsVerbose);
            Line("Setting Port", settings.Port);
            Line("Setting Name", settings.Name.Length > 0 ? "set" : "empty");
            Line("Setting Password", settings.Password.Length > 0 ? "set" : "empty");
        }

        return text.ToString();
    }

    /// <summary>Everything personal the launcher knows about this PC.</summary>
    public static Scrubber MakeScrubber(CoopSettings? settings, string? friendAddress)
    {
        var secrets = new List<(string?, string)>
        {
            (settings?.Password, "<password>"),
            (settings?.Name, "<player>"),
            (friendAddress, "<address>"),
            (Environment.UserName, "<user>"),
            (Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), "<user>"),
            (Environment.MachineName, "<pc>"),
        };
        secrets.AddRange(Steam.FindPlayerNames().Select(name => ((string?)name, "<player>")));
        return new Scrubber(secrets);
    }
}
