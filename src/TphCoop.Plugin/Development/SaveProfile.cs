using System;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Development;

/// <summary>
/// Moves all of the game's data to a separate folder, so test copies never touch real saves.
/// The game is stopped at once if that ever fails.
/// </summary>
internal sealed class SaveProfile : MonoBehaviour
{
    private static string s_name = "";
    private static string s_folder = "";
    private static readonly ManualLogSource s_log = PluginLog.For("Profile");
    private static bool s_active;

    public static string FolderFor(string profile) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TphCoop", "profiles", profile);

    public static void Prepare(string profile, GameObject host)
    {
        s_name = profile;
        s_folder = FolderFor(profile);
        Directory.CreateDirectory(s_folder);

        new Harmony("tphcoop.saveprofile").PatchAll(typeof(ApplyPatch));
        host.AddComponent<SaveProfile>();

        // Only one of two test copies can have the focus, and the other one must keep running.
        Application.runInBackground = true;
    }

    private void Update()
    {
        // The game may set this again while it starts.
        Application.runInBackground = true;

        if (s_active && !IsInUse())
        {
            GameProcess.StopNow(s_log, $"It left the save profile and now uses '{Directories.GameOutputDirectory}'.");
        }
    }

    private static bool IsInUse() =>
        string.Equals(Directories.GameOutputDirectory, s_folder, StringComparison.OrdinalIgnoreCase);

    private static void Apply()
    {
        // Every data path in the game is built from this field.
        FieldInfo field = AccessTools.Field(typeof(Directories), "CachedPersistentDataPath")
            ?? throw new MissingFieldException(nameof(Directories), "CachedPersistentDataPath");
        field.SetValue(null, s_folder);

        if (!IsInUse())
        {
            throw new InvalidOperationException($"The game still uses '{Directories.GameOutputDirectory}'.");
        }

        s_active = true;
        s_log.LogInfo($"Save profile '{s_name}' active: {s_folder}");
    }

    /// <summary>
    /// Plugins start while the static constructor of Directories is still running, and it sets the path when it
    /// finishes. Initialise is the first call after that, and comes before the game reads or writes any file.
    /// </summary>
    [HarmonyPatch(typeof(Directories), nameof(Directories.Initialise))]
    private static class ApplyPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            if (s_active)
            {
                return;
            }

            try
            {
                Apply();
            }
            catch (Exception exception)
            {
                GameProcess.StopNow(s_log, exception.ToString());
            }
        }
    }
}
