using System;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Mirror;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Stops the host's clock while a friend joins. The game uses the same pause for its own windows and switches it off again
/// when they close, so setting it once is not enough.
/// </summary>
internal static class TimeFreeze
{
    private static bool s_before;

    public static bool IsOn { get; private set; }

    public static void Start(Level level)
    {
        if (IsOn)
        {
            return;
        }

        s_before = level.GameTime.IsSuperPaused;
        IsOn = true;
        level.GameTime.IsSuperPaused = true;
    }

    /// <param name="level">Null when the hospital is closed.</param>
    public static void Stop(Level? level)
    {
        if (!IsOn)
        {
            return;
        }

        IsOn = false;
        if (level != null)
        {
            level.GameTime.IsSuperPaused = s_before;
        }
    }

    /// <summary>Everything that starts, stops or speeds up the clock ends here.</summary>
    [HarmonyPatch(typeof(GameTime), "UpdateTimeScale")]
    internal static class Patch
    {
        [HarmonyPrefix]
        private static bool Prefix(GameTime __instance, ref bool ____isSuperPaused, ref bool ____isPausedByMenu)
        {
            try
            {
                ____isSuperPaused |= IsOn;
                if (HospitalClock.Current?.FindScale(__instance) is { } scale)
                {
                    // Some menus pause in a second way, which other parts of the game look at.
                    ____isPausedByMenu = false;
                    Time.timeScale = scale;
                    return false;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(TimeFreeze), exception);
            }

            return true;
        }
    }
}
