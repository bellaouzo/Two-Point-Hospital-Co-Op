using System;
using System.IO;
using System.Text.RegularExpressions;

namespace TphCoop.Launcher.Logic;

/// <summary>What the mod wrote to coop.log since the game was started.</summary>
internal sealed class CoopLog
{
    public const string RelativePath = @"BepInEx\coop.log";

    private const int MaxLength = 4 * 1024 * 1024;

    private static readonly Regex s_line = new(@"^\d{4}-\d\d-\d\dT[\d:.]+Z +\S+ +(?<level>\w+) +\[(?<system>\w+)\] (?<text>.*)$");
    private static readonly Regex s_end = new(@"^Ended \((?<reason>\w+)\): (?<text>.*)$");

    private string _path = "";
    private DateTime _startedUtc;
    private LogTail? _tail;

    /// <summary>The mod runs, so the switch worked.</summary>
    public bool IsCoopOn { get; private set; }

    public bool HasMenu { get; private set; }

    /// <summary>The mod's own reason for staying off, or null.</summary>
    public string? OffReason { get; private set; }

    /// <summary>Why the last try to connect failed, or null when it worked or there was none.</summary>
    public string? JoinProblem { get; private set; }

    /// <summary>True when nobody answered. The other reasons come with a text that says enough.</summary>
    public bool HadNoAnswer { get; private set; }

    /// <summary>The two players are connected right now.</summary>
    public bool IsConnected { get; private set; }

    /// <summary>Follows the log of one start. One from an earlier start counts as empty.</summary>
    public static CoopLog Of(string gameFolder, DateTime startedUtc)
    {
        var path = Path.Combine(gameFolder, RelativePath);
        return new CoopLog { _path = path, _startedUtc = startedUtc, _tail = new LogTail(path, MaxLength) };
    }

    /// <summary>Takes in what is new since the last time.</summary>
    public void Refresh()
    {
        try
        {
            if (_tail != null && File.Exists(_path) && File.GetLastWriteTimeUtc(_path) >= _startedUtc)
            {
                var text = _tail.Read();
                if (_tail.IsNewFile)
                {
                    // Steam can start the game a second time, and then the log starts over as well.
                    IsCoopOn = HasMenu = HadNoAnswer = IsConnected = false;
                    OffReason = JoinProblem = null;
                }

                Add(text);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The next look may work.
        }
    }

    internal static CoopLog Parse(string text)
    {
        var log = new CoopLog();
        log.Add(text);
        return log;
    }

    private void Add(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var match = s_line.Match(line.TrimEnd('\r'));
            if (match.Success)
            {
                IsCoopOn = true;
                Follow(match.Groups["level"].Value, match.Groups["system"].Value, match.Groups["text"].Value);
            }
        }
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
            var isJoined = text.StartsWith("Joined", StringComparison.Ordinal);
            IsConnected = isJoined || (IsConnected && !end.Success && text is not ("Session closed" or "Connecting" or "Waiting for a player"));
            var reason = end.Success ? end.Groups["reason"].Value : "";
            if (reason is "NoAnswer" or "Refused" or "JoinStopped")
            {
                JoinProblem = end.Groups["text"].Value;
                HadNoAnswer = reason == "NoAnswer";
            }
            else if (end.Success || text == "Connecting" || isJoined)
            {
                JoinProblem = null;
                HadNoAnswer = false;
            }
        }
    }
}
