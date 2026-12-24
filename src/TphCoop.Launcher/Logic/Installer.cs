using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using TphCoop.Core.Launch;

namespace TphCoop.Launcher.Logic;

internal enum InstallProblem
{
    GameRunning,
    OtherLoader,

    /// <summary>A file is in the way that the launcher did not add.</summary>
    FileInTheWay,
    LauncherTooOld,

    /// <summary>Windows does not allow changes in this folder.</summary>
    NoAccess,

    /// <summary>A file disappeared or changed right after it was written.</summary>
    FileTakenAway,
    WriteFailed,
}

internal sealed class InstallException(InstallProblem problem, string detail, bool isRestored = true, Exception? inner = null)
    : Exception($"{problem}: {detail}", inner)
{
    public InstallProblem Problem { get; } = problem;

    /// <summary>A file name or a message from Windows.</summary>
    public string Detail { get; } = detail;

    /// <summary>False when some files could not be put back.</summary>
    public bool IsRestored { get; } = isRestored;
}

internal readonly struct InstallProgress(int done, int total)
{
    public int Done { get; } = done;

    public int Total { get; } = total;
}

/// <summary>Adds, updates, repairs and removes co-op in a game folder. Every action either finishes or changes nothing.</summary>
internal sealed class Installer(Bundle bundle, Func<string, bool> isRunning)
{
    private const string Settings = CoopSettings.RelativePath;
    private const string LoaderConfig = @"BepInEx\config\BepInEx.cfg";
    private const string CacheFolder = @"BepInEx\cache";

    // The loader and the mod create some of these on their own.
    private static readonly string[] s_folders =
    {
        "BepInEx", @"BepInEx\core", @"BepInEx\plugins", Bundle.ModFolder, @"BepInEx\config", CacheFolder, @"BepInEx\patchers",
    };

    private static readonly Regex s_loaderLog = new(@"^LogOutput\.log(\.\d+)?$", RegexOptions.IgnoreCase);

    /// <summary>Installs, updates or repairs, whatever is needed. Files that are already right stay untouched.</summary>
    /// <exception cref="InstallException">Nothing was changed, unless it says otherwise.</exception>
    /// <exception cref="OperationCanceledException">Cancelled. Nothing was changed.</exception>
    public void Install(string gameFolder, IProgress<InstallProgress>? progress = null, CancellationToken cancel = default)
    {
        RefuseWhileRunning(gameFolder);
        var status = InstallStatus.Check(gameFolder, bundle);
        if (status.State is InstallState.OtherLoader or InstallState.NewerInstalled)
        {
            var isNewer = status.State == InstallState.NewerInstalled;
            throw new InstallException(isNewer ? InstallProblem.LauncherTooOld : InstallProblem.OtherLoader, status.Version);
        }

        var before = status.List;
        var list = Plan(gameFolder, before);
        Run(gameFolder, change =>
        {
            // Written first, so that a repair is possible if the PC goes off in the middle.
            change.Write(InstallList.RelativePath, JsonFile.Write(list));
            for (var i = 0; i < bundle.Files.Count; i++)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Report(new InstallProgress(i, list.FileCount));
                var file = bundle.Files[i];
                if (!HasContent(gameFolder, file))
                {
                    change.Write(file.Path, file.Content);
                }
            }

            foreach (var old in before?.Files.Where(file => !list.Has(file.Path!)) ?? Enumerable.Empty<InstalledFile>())
            {
                change.Delete(old.Path!);
            }

            cancel.ThrowIfCancellationRequested();
            if (bundle.Files.FirstOrDefault(file => !HasContent(gameFolder, file)) is { } lost)
            {
                throw new InstallException(InstallProblem.FileTakenAway, lost.Path);
            }

            list.IsComplete = true;
            change.Write(InstallList.RelativePath, JsonFile.Write(list));
            progress?.Report(new InstallProgress(list.FileCount, list.FileCount));
        });
    }

    /// <summary>Deletes what the launcher added and what the loader and the mod wrote themselves. Everything else stays.</summary>
    /// <exception cref="InstallException">Nothing was changed, unless it says otherwise.</exception>
    public void Remove(string gameFolder, bool deleteSettings)
    {
        RefuseWhileRunning(gameFolder);
        var status = InstallStatus.Check(gameFolder, bundle);
        if (status.List is not { } list)
        {
            return;
        }

        Run(gameFolder, change =>
        {
            foreach (var file in list.Files)
            {
                change.Delete(file.Path!);
            }

            foreach (var file in FindOwnFiles(gameFolder, keepLoaderConfig: status.OtherMods.Count > 0))
            {
                if (!list.Keep.Contains(file, StringComparer.OrdinalIgnoreCase))
                {
                    change.Delete(file);
                }
            }

            if (deleteSettings)
            {
                change.Delete(Settings);
            }

            change.Delete(InstallList.RelativePath);

            // The longest names first, so a folder is empty by the time it is its turn.
            foreach (var folder in list.Folders.OrderByDescending(folder => folder.Length))
            {
                change.DeleteFolderIfEmpty(folder);
            }
        });
    }

    /// <summary>Makes the list of what will be ours, and refuses when something else is in the way.</summary>
    private InstallList Plan(string gameFolder, InstallList? before)
    {
        // A damaged list says nothing about single files. One with exactly our content can only be ours.
        var isListDamaged = before == null && InstallList.Exists(gameFolder);
        foreach (var file in bundle.Files)
        {
            var path = Resolve(gameFolder, file.Path);
            if ((File.Exists(path) || Directory.Exists(path)) && before?.Has(file.Path) != true
                && !(isListDamaged && HasContent(gameFolder, file)))
            {
                throw new InstallException(InstallProblem.FileInTheWay, file.Path);
            }
        }

        var newFolders = s_folders.Where(folder => IsNewOrLeftOver(Path.Combine(gameFolder, folder)));
        return new InstallList
        {
            Version = bundle.Version,
            LoaderVersion = bundle.LoaderVersion,
            Files = bundle.Files.Select(file => new InstalledFile(file.Path, file.Hash)).ToList(),
            Folders = (isListDamaged ? s_folders : newFolders.Concat(before?.Folders ?? Enumerable.Empty<string>()))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            Keep = before?.Keep ?? (isListDamaged ? new List<string>() : FindOwnFiles(gameFolder, false).ToList()),
        };
    }

    /// <summary>A folder that only holds our settings stayed behind when co-op was removed earlier.</summary>
    private static bool IsNewOrLeftOver(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return true;
        }

        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Take(2).ToList();
        return files.Count == 1 && files[0].EndsWith("\\" + Settings, StringComparison.OrdinalIgnoreCase);
    }

    private void RefuseWhileRunning(string gameFolder)
    {
        if (isRunning(gameFolder))
        {
            throw new InstallException(InstallProblem.GameRunning, GameFolder.ProgramName);
        }
    }

    /// <summary>Carries out the changes. If one fails, all of them are taken back.</summary>
    private static void Run(string gameFolder, Action<FileTransaction> work)
    {
        var change = new FileTransaction(gameFolder);
        try
        {
            work(change);
        }
        catch (Exception exception)
        {
            var isRestored = change.RollBack();
            if (exception is OperationCanceledException && isRestored)
            {
                throw;
            }

            var problem = exception is InstallException own ? own.Problem
                : exception is UnauthorizedAccessException ? InstallProblem.NoAccess
                : InstallProblem.WriteFailed;
            throw new InstallException(problem, (exception as InstallException)?.Detail ?? exception.Message, isRestored, exception);
        }
    }

    private static string Resolve(string gameFolder, string relative)
    {
        try
        {
            return SafePath.Resolve(gameFolder, relative);
        }
        catch (InvalidDataException exception)
        {
            throw new InstallException(InstallProblem.FileInTheWay, relative, true, exception);
        }
    }

    private static bool HasContent(string gameFolder, BundleFile file)
    {
        var path = SafePath.Resolve(gameFolder, file.Path);
        return File.Exists(path) && new FileInfo(path).Length == file.Content.Length && BundleFile.HashOf(File.ReadAllBytes(path)) == file.Hash;
    }

    /// <summary>Files that the loader and the mod write while the game runs.</summary>
    private static IEnumerable<string> FindOwnFiles(string gameFolder, bool keepLoaderConfig)
    {
        var found = NamesIn(gameFolder, "").Where(SafePath.IsCrashLog).ToList();
        found.AddRange(NamesIn(gameFolder, SafePath.LoaderFolder)
            .Where(name => s_loaderLog.IsMatch(name) || name.Equals("coop.log", StringComparison.OrdinalIgnoreCase)
                || name.Equals(Path.GetFileName(StartRequest.RelativePath), StringComparison.OrdinalIgnoreCase))
            .Select(name => $@"{SafePath.LoaderFolder}\{name}"));
        found.AddRange(NamesIn(gameFolder, CacheFolder).Select(name => $@"{CacheFolder}\{name}"));
        if (!keepLoaderConfig && File.Exists(Path.Combine(gameFolder, LoaderConfig)))
        {
            found.Add(LoaderConfig);
        }

        return found;
    }

    private static IEnumerable<string> NamesIn(string gameFolder, string relative)
    {
        var folder = Path.Combine(gameFolder, relative);
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder).Select(path => Path.GetFileName(path)) : Enumerable.Empty<string>();
    }
}
