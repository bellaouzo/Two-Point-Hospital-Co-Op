using System.Diagnostics;
using System.Linq;
using BepInEx.Logging;

namespace TphCoop.Plugin.Development;

internal static class GameProcess
{
    /// <summary>Ends the game without running its shutdown code, which would save.</summary>
    public static void StopNow(ManualLogSource? log, string reason)
    {
        log?.LogFatal($"Stopping the game to protect your saves. {reason}");
        foreach (var listener in Logger.Listeners.OfType<DiskLogListener>())
        {
            listener.LogWriter?.Flush();
        }

        Process.GetCurrentProcess().Kill();
    }
}
