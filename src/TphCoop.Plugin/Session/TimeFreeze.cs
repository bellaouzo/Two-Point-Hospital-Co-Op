using System;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Stops the hospital's clock while a friend joins, and for a guest as long as nothing is synced yet (M2.4). The game uses
/// the same pause for its own windows and switches it off again when they close, so setting it once is not enough.
/// </summary>
internal static class TimeFreeze
{
    private static bool s_before;

    public static bool IsOn { get; private set; }

    /// <param name="level">Null when the hospital is still going to be opened.</param>
    public static void Start(Level? level)
    {
        if (IsOn)
        {
            return;
        }

        s_before = level?.GameTime.IsSuperPaused ?? false;
        IsOn = true;
        if (level != null)
        {
            level.GameTime.IsSuperPaused = true;
        }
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

    /// <summary>Everything that starts or stops the clock ends here.</summary>
    [HarmonyPatch(typeof(GameTime), "UpdateTimeScale")]
    internal static class Patch
    {
        [HarmonyPrefix]
        private static void Prefix(ref bool ____isSuperPaused)
        {
            try
            {
                ____isSuperPaused |= IsOn;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(TimeFreeze), exception);
            }
        }
    }
}
