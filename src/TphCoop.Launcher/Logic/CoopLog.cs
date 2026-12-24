using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TphCoop.Launcher.Logic;

/// <summary>What the mod wrote to coop.log since the game was started.</summary>
internal sealed class CoopLog
{
    public const string RelativePath = @"BepInEx\coop.log";

    private const int MaxLength = 4 * 1024 * 1024;

    private static readonly Regex s_line = new(@"^\d{4}-\d\d-\d\dT[\d:.]+Z +\S+ +(?<level>\w+) +\[(?<system>\w+)\] (?<text>.*)$");
    private static readonly Regex s_end = new(@"^Ended \((?<reason>\w+)\): (?<text>.*)$");

    /// <summary>The mod runs, so the switch worked.</summary>
    public bool IsCoopOn { get; private set; }

    public bool HasMenu { get; private set; }

    /// <summary>The mod's own reason for staying off, or null.</summary>
    public string? OffReason { get; private set; }

    /// <summary>Why the last try to connect failed, or null when it worked or there was none.</summary>
    public string? JoinProblem { get; private set; }

    /// <summary>True when nobody answered. The other reasons come with a text that says enough.</summary>
    public bool HadNoAnswer { get; private set; }

    /// <summary>Reads the log. One from an earlier start counts as empty.</summary>
    public static CoopLog Read(string gameFolder, DateTime startedUtc)
    {
        try
        {
            var path = Path.Combine(gameFolder, RelativePath);
            if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < startedUtc)
            {
                return new CoopLog();
            }

            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            file.Seek(Math.Max(0, file.Length - MaxLength), SeekOrigin.Begin);
            using var reader = new StreamReader(file, Encoding.UTF8);
            return Parse(reader.ReadToEnd());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new CoopLog();
        }
    }

    internal static CoopLog Parse(string text)
    {
        var log = new CoopLog();
        foreach (var line in text.Split('\n'))
        {
            var match = s_line.Match(line.TrimEnd('\r'));
            if (match.Success)
            {
                log.IsCoopOn = true;
                log.Follow(match.Groups["level"].Value, match.Groups["system"].Value, match.Groups["text"].Value);
            }
        }

        return log;
    }

    private void Follow(string level, string system, string text)
    {
        if (system == "Startup")
        {
            HasMenu |= text.StartsWith("Main menu reached", StringComparison.Ordinal);
            OffReason ??= level == "Error" && text.StartsWith("Co-op is off", StringComparison.Ordinal) ? text : null;
        }
        else if (system == "Session")
        {
            var end = s_end.Match(text);
            var reason = end.Success ? end.Groups["reason"].Value : "";
            if (reason is "NoAnswer" or "Refused" or "JoinStopped")
            {
                JoinProblem = end.Groups["text"].Value;
                HadNoAnswer = reason == "NoAnswer";
            }
            else if (end.Success || text == "Connecting" || text.StartsWith("Joined", StringComparison.Ordinal))
            {
                JoinProblem = null;
                HadNoAnswer = false;
            }
        }
    }
}
