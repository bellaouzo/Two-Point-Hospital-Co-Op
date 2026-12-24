using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher;

/// <summary>Opens folders, copies text and collects a bug report.</summary>
internal static class Support
{
    /// <summary>Shows the folder with the logs. Returns false when there are none yet.</summary>
    public static bool OpenLogs(string? gameFolder)
    {
        var folder = gameFolder == null ? "" : Path.Combine(gameFolder, SafePath.LoaderFolder);
        if (!File.Exists(Path.Combine(folder, "LogOutput.log")) && !File.Exists(Path.Combine(folder, "coop.log")))
        {
            // Without a start with co-op there is only the game's own log.
            folder = Path.GetDirectoryName(BugReport.DefaultPlayerLog)!;
        }

        if (!Directory.Exists(folder))
        {
            return false;
        }

        OpenFolder(folder);
        return true;
    }

    public static void OpenFolder(string folder)
    {
        if (Directory.Exists(folder))
        {
            using var opened = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
    }

    /// <summary>Returns what to write on the button afterwards.</summary>
    public static string CopyText(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return "Copied";
        }
        catch (COMException)
        {
            return "Not copied. Another program uses the clipboard.";
        }
    }

    public static Scrubber MakeScrubber(LauncherModel launcher) =>
        BugReport.MakeScrubber(launcher.IsInstalled ? CoopSettings.Load(launcher.Game!.FolderPath) : null, launcher.Memory.FriendAddress);

    public static void ShowFile(string path)
    {
        using var explorer = Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    public static BugReport PrepareReport(LauncherModel launcher, bool isSteamRunning)
    {
        var folder = launcher.Game?.FolderPath;
        var settings = launcher.IsInstalled ? CoopSettings.Load(folder!) : null;
        var facts = BugReport.DescribeFacts(launcher.Game, launcher.Install, launcher.Bundle, settings, launcher.IsSteamCopy, isSteamRunning);
        return new BugReport(BugReport.FindLogs(folder), facts, MakeScrubber(launcher));
    }
}
