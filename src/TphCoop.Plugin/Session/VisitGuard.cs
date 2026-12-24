using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Protects a guest's own game while a friend's career is loaded. The save slots lead to a temporary folder with the
/// friend's snapshot, and the game cannot write or delete anything except room templates and settings. The patches that
/// ask this class are in VisitGuardPatches.
/// </summary>
internal static class VisitGuard
{
    private static readonly ManualLogSource s_log = PluginLog.For("Guard");
    private static readonly HashSet<string> s_reported = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string s_allFolders = Path.Combine(Path.GetTempPath(), "TphCoop");
    private static int s_slotBefore;

    /// <summary>True from before the friend's career is loaded until this player is back in the main menu.</summary>
    public static bool IsActive { get; private set; }

    public static string Folder { get; } = Path.Combine(s_allFolders, $"visit-{Process.GetCurrentProcess().Id}");

    public static void Begin(App app, Snapshot snapshot)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllBytes(Path.Combine(Folder, "career.csav"), snapshot.Career);

        // Not named after the hospital's ID, because that comes from the other PC. The game reads the ID from the file.
        File.WriteAllBytes(Path.Combine(Folder, "hospital.sav"), snapshot.Level);

        s_reported.Clear();
        s_slotBefore = app.SaveSystem.CurrentSaveSlot;
        IsActive = true;
        var find = AccessTools.Method(typeof(SaveSystem), "SaveLocationForSlot")
            ?? throw new MissingMethodException(nameof(SaveSystem), "SaveLocationForSlot");
        if ((string)find.Invoke(null, new object[] { 0 }) != Folder)
        {
            throw new InvalidOperationException("The save slots still lead to this player's own saves.");
        }

        app.SaveSystem.Refresh();
        s_log.LogInfo("Own saves are protected");
    }

    /// <summary>Only call this when the friend's career is no longer loaded.</summary>
    public static void End(App app)
    {
        if (!IsActive)
        {
            return;
        }

        try
        {
            // The career may have changed the profile in memory, for example what is unlocked. The file still has the real one.
            var profile = AccessTools.Field(typeof(App), "_userProfile") ?? throw new MissingFieldException(nameof(App), "_userProfile");
            profile.SetValue(app, UserProfile.LoadOrCreateNew(app));
        }
        finally
        {
            IsActive = false;
        }

        app.SaveSystem.CurrentSaveSlot = s_slotBefore;
        app.SaveSystem.Refresh();
        Delete(Folder);
        s_log.LogInfo("Own saves are in use again");
    }

    /// <summary>For when the game closes during a visit.</summary>
    public static void DeleteFolder() => Delete(Folder);

    /// <summary>Removes what a crash left behind.</summary>
    public static void DeleteOldFolders()
    {
        if (!Directory.Exists(s_allFolders))
        {
            return;
        }

        foreach (var folder in Directory.GetDirectories(s_allFolders, "visit-*"))
        {
            if (!int.TryParse(Path.GetFileName(folder).Substring("visit-".Length), out var id) || !IsRunning(id))
            {
                Delete(folder);
            }
        }
    }

    /// <summary>True when the game may change this file or folder now.</summary>
    public static bool Allows(string path)
    {
        if (!IsActive || IsPersonal(path))
        {
            return true;
        }

        if (s_reported.Add(path))
        {
            s_log.LogInfo($"Not changed: {Path.GetFileName(path)}");
        }

        return false;
    }

    /// <summary>These belong to the player and not to a career. Temporary names start with the real one.</summary>
    private static bool IsPersonal(string path)
    {
        var full = Path.GetFullPath(path);
        return full.StartsWith(Path.GetFullPath(SaveSystem.RoomTemplatesSaveLocation) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(Path.GetFullPath(Preferences.PreferencesFilePath), StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(Path.GetFullPath(LocalPreferences.PreferencesFilePath), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRunning(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void Delete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_log.LogWarning($"A temporary folder could not be deleted: {exception.GetType().Name}");
        }
    }
}
