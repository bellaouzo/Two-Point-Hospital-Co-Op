using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TphCoop.Core.Launch;

namespace TphCoop.Launcher.Logic;

/// <summary>When each career slot was last played. Only looks at names and dates, and never opens or changes a save.</summary>
internal static class Careers
{
    /// <summary>The game keeps the saves here, in one folder for each Steam account.</summary>
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(BugReport.DefaultPlayerLog)!, "Cloud");

    /// <summary>One entry for each slot. Null means that the slot is empty.</summary>
    /// <param name="folder">The folder with one folder for each account.</param>
    /// <param name="account">The number of the Steam account, or 0 to take the account that played last.</param>
    public static IReadOnlyList<DateTime?> Find(string folder, uint account)
    {
        try
        {
            if (account != 0)
            {
                return Read(Path.Combine(folder, account.ToString(CultureInfo.InvariantCulture)));
            }

            return (Directory.Exists(folder) ? Directory.GetDirectories(folder) : Array.Empty<string>())
                .Select(Read)
                .OrderByDescending(slots => slots.Max())
                .FirstOrDefault() ?? new DateTime?[StartRequest.Slots];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new DateTime?[StartRequest.Slots];
        }
    }

    public static string Describe(DateTime? played, DateTime now)
    {
        if (played is not { } time)
        {
            return "New career";
        }

        var days = (now.Date - time.Date).Days;
        return days <= 0 ? "Played today"
            : days == 1 ? "Yesterday"
            : "Played " + time.ToString(time.Year == now.Year ? "d MMM" : "MMM yyyy", CultureInfo.InvariantCulture);
    }

    private static DateTime?[] Read(string account) => Enumerable.Range(1, StartRequest.Slots)
        .Select(slot => Path.Combine(account, "Saves", "Slot" + slot, "career.csav"))
        .Select(path => File.Exists(path) ? File.GetLastWriteTime(path) : (DateTime?)null)
        .ToArray();
}
