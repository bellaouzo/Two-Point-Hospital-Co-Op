using System;
using System.Collections.Generic;
using System.IO;
using TphCoop.Core.Launch;

namespace TphCoop.Launcher.Logic;

/// <summary>What the launcher knows about this PC right now, and what it can do with it.</summary>
internal sealed class LauncherModel
{
    private readonly Func<string, int?> _findGame;
    private readonly string _careers;

    public LauncherModel(Bundle bundle, Steam steam, LauncherMemory memory, Func<string, int?>? findGame = null, string? careers = null)
    {
        Bundle = bundle;
        Steam = steam;
        Memory = memory;
        _careers = careers ?? Careers.DefaultFolder;
        _findGame = findGame ?? (folder => RunningGame.Find(folder));
        Installer = new Installer(bundle, folder => _findGame(folder) != null);
    }

    public Bundle Bundle { get; }

    public Steam Steam { get; }

    public LauncherMemory Memory { get; }

    public Installer Installer { get; }

    /// <summary>The game folder in use, or null when none was found.</summary>
    public GameFolder? Game { get; private set; }

    public InstallStatus? Install { get; private set; }

    /// <summary>True when the player chose a folder without the game in it.</summary>
    public bool WasWrongFolder { get; private set; }

    /// <summary>True when Steam manages this copy of the game.</summary>
    public bool IsSteamCopy { get; private set; }

    /// <summary>Whether to begin with a Steam invite. Without a Steam copy there are none.</summary>
    public bool UsesSteam => IsSteamCopy && !Memory.IsByAddress;

    public bool IsInstalled => Install is { IsInstalled: true };

    /// <summary>The player can switch the notice about updates off. Nothing is ever downloaded or asked for.</summary>
    public bool ShowsUpdate => Install?.State == InstallState.UpdateAvailable && !Memory.IsUpdateCheckOff;

    /// <summary>Looks at the disk again. Reads one large file, so call it outside the window's thread.</summary>
    public void Refresh()
    {
        // A chosen folder counts even when it is wrong now, unless the game is gone from there.
        var chosen = Memory.GameFolder is { Length: > 0 } folder ? GameFolder.Check(folder) : null;
        if (chosen == null || chosen.Problem == GameProblem.NoGame)
        {
            chosen = Steam.FindGame() is { } found ? GameFolder.Check(found) : null;
        }

        Game = chosen;
        Install = null;
        IsSteamCopy = chosen != null && Steam.Manages(chosen.FolderPath);
        if (chosen == null)
        {
            return;
        }

        try
        {
            Install = InstallStatus.Check(chosen.FolderPath, Bundle);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Game = GameFolder.Unreadable(chosen);
        }
    }

    /// <summary>Uses another folder from now on, if the game is in it.</summary>
    public void ChooseFolder(string folder)
    {
        WasWrongFolder = !File.Exists(Path.Combine(folder, GameFolder.ProgramName));
        if (!WasWrongFolder)
        {
            Memory.GameFolder = Path.GetFullPath(folder);
            Memory.Save();
        }

        Refresh();
    }

    public void RememberWay(bool isSteam)
    {
        Memory.IsByAddress = !isSteam;
        Memory.Save();
    }

    public void RememberSlot(int slot)
    {
        Memory.Slot = slot;
        Memory.Save();
    }

    /// <summary>When each career slot was last played. Null for an empty one.</summary>
    public IReadOnlyList<DateTime?> FindCareers() => Careers.Find(_careers, IsSteamCopy ? Steam.FindAccount() : 0);

    /// <summary>Leaves the player's choice for the mod, or takes an old one away for a start without co-op.</summary>
    /// <exception cref="IOException">Windows did not write or delete the file.</exception>
    /// <exception cref="UnauthorizedAccessException">The same, because the folder does not allow it.</exception>
    public void LeaveRequest(StartRequest? request)
    {
        var path = SafePath.Resolve(Game!.FolderPath, StartRequest.RelativePath);
        if (request != null)
        {
            request.Write(path, DateTime.UtcNow);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The process number of the game, or null.</summary>
    public int? FindRunningGame() => Game == null ? null : _findGame(Game.FolderPath);

    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not start it.</exception>
    public void StartGame(bool withCoop) => GameStart.Plan(Game!.FolderPath, withCoop, Steam).Run();
}
