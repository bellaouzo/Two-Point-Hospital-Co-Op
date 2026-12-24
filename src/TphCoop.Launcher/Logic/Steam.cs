using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace TphCoop.Launcher.Logic;

/// <summary>Where Steam keeps its games. Only reads, and works without Steam too.</summary>
internal sealed class Steam(IReadOnlyList<string> folders)
{
    public const string GameId = "535930";

    private const string UserKey = @"HKEY_CURRENT_USER\Software\Valve\Steam";

    /// <summary>The Steam program, or null when Steam is not installed.</summary>
    public string? Program => folders.Select(folder => Path.Combine(folder, "steam.exe")).FirstOrDefault(File.Exists);

    public static Steam FromRegistry()
    {
        var found = new[]
        {
            ReadRegistry(UserKey, "SteamPath"),
            ReadRegistry(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            ReadRegistry(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath"),
        };
        return new Steam(found.OfType<string>().Select(folder => TryFullPath(folder)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>The player's own names in Steam, to keep them out of a bug report.</summary>
    public static IEnumerable<string> FindPlayerNames() =>
        new[] { ReadRegistry(UserKey, "AutoLoginUser"), ReadRegistry(UserKey, "LastGameNameUsed") }.OfType<string>();

    /// <summary>The folder Steam installed the game to, or null.</summary>
    public string? FindGame() => GameFolders().FirstOrDefault(folder => File.Exists(Path.Combine(folder, GameFolder.ProgramName)));

    /// <summary>True when Steam manages this copy of the game. Such a copy has to be started by Steam.</summary>
    public bool Manages(string gameFolder) =>
        Program != null && GameFolders().Any(folder => string.Equals(folder, TryFullPath(gameFolder), StringComparison.OrdinalIgnoreCase));

    private IEnumerable<string> GameFolders()
    {
        foreach (var library in Libraries())
        {
            var list = TryRead(Path.Combine(library, "steamapps", $"appmanifest_{GameId}.acf"));
            if (list == null || !Vdf.Parse(list).Blocks.TryGetValue("AppState", out var state)
                || !state.Texts.TryGetValue("installdir", out var name) || name.Trim().Length == 0)
            {
                continue;
            }

            if (TryFullPath(library, "steamapps", "common", name) is { } folder)
            {
                yield return folder;
            }
        }
    }

    private IEnumerable<string> Libraries()
    {
        var found = new List<string>(folders);
        foreach (var folder in folders)
        {
            var text = TryRead(Path.Combine(folder, "steamapps", "libraryfolders.vdf")) ?? TryRead(Path.Combine(folder, "config", "libraryfolders.vdf"));
            if (text == null || !Vdf.Parse(text).Blocks.TryGetValue("libraryfolders", out var list))
            {
                continue;
            }

            // Today every library is a block with a path. Before 2021 it was only the path, next to other values.
            found.AddRange(list.Blocks.Values.Select(block => block.Texts.TryGetValue("path", out var path) ? path : ""));
            found.AddRange(list.Texts.Where(entry => int.TryParse(entry.Key, out _)).Select(entry => entry.Value));
        }

        return found.Select(path => TryFullPath(path)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static string? TryFullPath(params string[] parts)
    {
        try
        {
            var path = Path.Combine(parts);
            return Path.IsPathRooted(path) ? Path.GetFullPath(path).TrimEnd('\\') : null;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private static string? TryRead(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The number of the account that is signed in to Steam, or 0.</summary>
    public static uint FindAccount()
    {
        try
        {
            return Registry.GetValue(UserKey + @"\ActiveProcess", "ActiveUser", null) is int account ? (uint)account : 0;
        }
        catch (Exception exception) when (exception is IOException or System.Security.SecurityException)
        {
            return 0;
        }
    }

    private static string? ReadRegistry(string key, string name)
    {
        try
        {
            return Registry.GetValue(key, name, null) as string is { Length: > 0 } text ? text : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
