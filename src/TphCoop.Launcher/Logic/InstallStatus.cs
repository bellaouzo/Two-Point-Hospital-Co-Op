using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TphCoop.Core;

namespace TphCoop.Launcher.Logic;

internal enum InstallState
{
    NotInstalled,
    Ready,

    /// <summary>Files are missing or changed.</summary>
    Damaged,
    UpdateAvailable,

    /// <summary>A newer launcher installed it.</summary>
    NewerInstalled,

    /// <summary>A mod loader is there that the launcher did not add.</summary>
    OtherLoader,
}

/// <summary>What is installed in a game folder, compared with what this launcher brings.</summary>
internal sealed class InstallStatus
{
    private static readonly string[] s_loaderMarks = { "winhttp.dll", "doorstop_config.ini", @"BepInEx\core" };

    private InstallStatus(InstallState state, InstallList? list, IReadOnlyList<string> damaged, IReadOnlyList<string> otherMods)
    {
        State = state;
        List = list;
        Damaged = damaged;
        OtherMods = otherMods;
    }

    public InstallState State { get; }

    public InstallList? List { get; }

    public string Version => List?.Version ?? "";

    /// <summary>Files from the list that are missing or changed.</summary>
    public IReadOnlyList<string> Damaged { get; }

    /// <summary>File names of plugins that do not belong to co-op.</summary>
    public IReadOnlyList<string> OtherMods { get; }

    public bool IsInstalled => List != null;

    public static InstallStatus Check(string gameFolder, Bundle bundle)
    {
        var otherMods = FindOtherMods(gameFolder);
        var list = InstallList.Load(gameFolder);
        if (list == null)
        {
            var isForeign = !InstallList.Exists(gameFolder) && FindLoaderMarks(gameFolder).Any();
            return new InstallStatus(isForeign ? InstallState.OtherLoader : InstallState.NotInstalled, null, Array.Empty<string>(), otherMods);
        }

        var damaged = list.Files.Where(file => !IsIntact(gameFolder, file)).Select(file => file.Path!).ToList();
        var order = Compare(list.Version, bundle.Version);
        var state = order > 0 ? InstallState.NewerInstalled
            : order < 0 ? InstallState.UpdateAvailable
            : damaged.Count > 0 || !list.IsComplete ? InstallState.Damaged

            // Test builds change without a new version number.
            : !IsSame(list, bundle) ? InstallState.UpdateAvailable
            : InstallState.Ready;
        return new InstallStatus(state, list, damaged, otherMods);
    }

    /// <summary>Compares version numbers. One that cannot be read counts as the oldest.</summary>
    internal static int Compare(string left, string right)
    {
        var a = System.Version.TryParse(left, out var first) ? first : new System.Version(0, 0);
        var b = System.Version.TryParse(right, out var second) ? second : new System.Version(0, 0);
        return a.CompareTo(b);
    }

    private static bool IsSame(InstallList list, Bundle bundle) =>
        list.Files.Count == bundle.Files.Count
        && bundle.Files.All(file => list.Files.Any(
            other => string.Equals(other.Path, file.Path, StringComparison.OrdinalIgnoreCase) && other.Hash == file.Hash));

    private static bool IsIntact(string gameFolder, InstalledFile file)
    {
        try
        {
            var path = SafePath.Resolve(gameFolder, file.Path!);
            return File.Exists(path) && GameBuild.HashFile(path) == file.Hash;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return false;
        }
    }

    private static IEnumerable<string> FindLoaderMarks(string gameFolder) =>
        s_loaderMarks.Select(mark => Path.Combine(gameFolder, mark)).Where(path => File.Exists(path) || HasFiles(path));

    private static bool HasFiles(string folder) =>
        Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();

    private static IReadOnlyList<string> FindOtherMods(string gameFolder)
    {
        var found = new List<string>();
        foreach (var name in new[] { "plugins", "patchers" })
        {
            var folder = Path.Combine(gameFolder, SafePath.LoaderFolder, name);
            var own = Path.Combine(gameFolder, Bundle.ModFolder) + "\\";
            if (Directory.Exists(folder))
            {
                found.AddRange(Directory.EnumerateFiles(folder, "*.dll", SearchOption.AllDirectories)
                    .Where(path => !path.StartsWith(own, StringComparison.OrdinalIgnoreCase)).Select(path => Path.GetFileName(path)));
            }
        }

        return found;
    }
}
