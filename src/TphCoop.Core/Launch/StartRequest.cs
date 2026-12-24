using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TphCoop.Core.Launch;

public enum StartMode
{
    Host,
    Join,
}

/// <summary>
/// What the player already chose in the launcher. It lies in the game folder for one start and is deleted when the mod reads
/// it. The command line would be simpler, but other programs can read that, and it would show the friend's address.
/// </summary>
public sealed class StartRequest
{
    public const string RelativePath = @"BepInEx\tphcoop-start.txt";
    public const int Slots = 3;

    /// <summary>Steam may have to update itself first. A note that is older belongs to a start that never happened.</summary>
    private static readonly TimeSpan s_validFor = TimeSpan.FromMinutes(10);

    private StartRequest(StartMode mode, bool isBySteam)
    {
        Mode = mode;
        IsBySteam = isBySteam;
    }

    public StartMode Mode { get; }

    public bool IsBySteam { get; }

    /// <summary>For a host. Counts from 0.</summary>
    public int Slot { get; private set; }

    /// <summary>For a host. The launcher saw no career in the slot.</summary>
    public bool IsNewCareer { get; private set; }

    /// <summary>For joining by address. Port and password are in the settings.</summary>
    public string Address { get; private set; } = "";

    public static StartRequest Host(bool isBySteam, int slot, bool isNewCareer) => new(StartMode.Host, isBySteam)
    {
        Slot = slot is >= 0 and < Slots ? slot : throw new ArgumentOutOfRangeException(nameof(slot)),
        IsNewCareer = isNewCareer,
    };

    public static StartRequest JoinBySteam() => new(StartMode.Join, true);

    public static StartRequest JoinByAddress(string address) => new(StartMode.Join, false)
    {
        Address = IsAddress(address) ? address : throw new ArgumentException("Not an address.", nameof(address)),
    };

    public void Write(string path, DateTime utcNow)
    {
        var lines = new[]
        {
            $"time={utcNow.ToString("o", CultureInfo.InvariantCulture)}",
            $"mode={Mode}",
            $"steam={IsBySteam}",
            $"slot={Slot}",
            $"new={IsNewCareer}",
            $"address={Address}",
        };
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    /// <summary>Reads the note and deletes it, so that it counts for one start only. Null when there is none that counts.</summary>
    /// <exception cref="IOException">It could not be read or deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The same, because Windows does not allow it.</exception>
    public static StartRequest? Take(string path, DateTime utcNow)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var text = File.ReadAllText(path);
        File.Delete(path);
        return Parse(text, utcNow);
    }

    private static StartRequest? Parse(string text, DateTime utcNow)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var parts in text.Split('\n').Select(line => line.TrimEnd('\r').Split(new[] { '=' }, 2)).Where(parts => parts.Length == 2))
        {
            values[parts[0]] = parts[1];
        }

        string Value(string key) => values.TryGetValue(key, out var value) ? value : "";
        if (!DateTime.TryParse(Value("time"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var time)
            || (utcNow - time.ToUniversalTime()).Duration() > s_validFor
            || !bool.TryParse(Value("steam"), out var isBySteam))
        {
            return null;
        }

        return Value("mode") switch
        {
            nameof(StartMode.Host) when int.TryParse(Value("slot"), NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
                && slot < Slots && bool.TryParse(Value("new"), out var isNew) => Host(isBySteam, slot, isNew),
            nameof(StartMode.Join) when isBySteam => JoinBySteam(),
            nameof(StartMode.Join) when IsAddress(Value("address")) => JoinByAddress(Value("address")),
            _ => null,
        };
    }

    private static bool IsAddress(string text) => text.Length is > 0 and <= 253 && text.Trim() == text && !text.Any(char.IsControl);
}
