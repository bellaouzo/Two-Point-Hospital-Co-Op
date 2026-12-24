using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace TphCoop.Launcher.Logic;

/// <summary>
/// Turns a relative name from an archive or an install list into a full path. Refuses names that lead out of the game folder,
/// or to a place where the launcher never adds anything. An edited list must not be able to delete a game file.
/// </summary>
internal static class SafePath
{
    public const string LoaderFolder = "BepInEx";

    private static readonly string[] s_rootFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version" };
    private static readonly Regex s_crashLog = new(@"^preloader_\d{8}_\d{6}_\d{3}\.log$", RegexOptions.IgnoreCase);

    /// <exception cref="InvalidDataException">The name is not one the launcher may touch.</exception>
    public static string Resolve(string gameFolder, string relative)
    {
        var parts = relative.Split('/', '\\');
        if (!IsAllowed(relative))
        {
            throw new InvalidDataException($"Refused the path '{relative}'.");
        }

        var root = Path.GetFullPath(gameFolder).TrimEnd('\\') + "\\";
        var full = Path.GetFullPath(root + string.Join("\\", parts));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Refused the path '{relative}'.");
        }

        RefuseLinks(root, parts);
        return full;
    }

    /// <summary>Whether the name alone is fine. Links can only be seen in a real folder.</summary>
    public static bool IsAllowed(string relative)
    {
        var parts = relative.Split('/', '\\');
        return !parts.Any(IsBad)
            && (string.Equals(parts[0], LoaderFolder, StringComparison.OrdinalIgnoreCase)
                || (parts.Length == 1 && (s_rootFiles.Contains(parts[0], StringComparer.OrdinalIgnoreCase) || IsCrashLog(parts[0]))));
    }

    /// <summary>The mod loader leaves such a file next to the game when it cannot start.</summary>
    public static bool IsCrashLog(string name) => s_crashLog.IsMatch(name);

    /// <summary>The same name for the same file, whatever slashes were used.</summary>
    public static string Normalize(string relative) => relative.Replace('/', '\\');

    private static bool IsBad(string part) =>
        part.Trim().Length == 0 || part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)
        || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0;

    /// <summary>A linked folder would lead somewhere else, although the path looks right.</summary>
    private static void RefuseLinks(string root, string[] parts)
    {
        var path = root;
        foreach (var part in parts)
        {
            path = Path.Combine(path, part);
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                return;
            }

            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException($"Refused the path '{string.Join("\\", parts)}', because '{part}' is a link.");
            }
        }
    }
}
