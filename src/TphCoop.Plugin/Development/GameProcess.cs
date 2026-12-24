using System.Diagnostics;
using BepInEx.Logging;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Development;

internal static class GameProcess
{
    /// <summary>
    /// Ends the game without running its shutdown code. That code can save, and it writes the window size to settings
    /// that all copies of the game share.
    /// </summary>
    public static void StopNow(ManualLogSource log, string reason)
    {
        log.LogMessage($"Stopping the game. {reason}");
        PluginLog.Close();
        Process.GetCurrentProcess().Kill();
    }
}
