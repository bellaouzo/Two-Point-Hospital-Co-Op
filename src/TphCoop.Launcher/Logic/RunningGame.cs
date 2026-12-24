using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TphCoop.Launcher.Logic;

/// <summary>Finds the game when it runs from a certain folder. Other copies of the game do not count.</summary>
internal static class RunningGame
{
    private const int QueryLimitedInformation = 0x1000;

    /// <summary>The process number of the game, or null when it is not running.</summary>
    public static int? Find(string gameFolder, string programName = GameFolder.ProgramName)
    {
        var program = Path.Combine(gameFolder, programName);
        var realProgram = RealPath(program);
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(programName)))
        {
            using (process)
            {
                // Without a path it may be our copy, started as administrator. Better to wait than to change files under it.
                var path = PathOf(process.Id);
                if (path == null ? !HasExited(process) : IsSame(path, program) || IsSame(path, realProgram))
                {
                    return process.Id;
                }
            }
        }

        return null;
    }

    public static bool IsSteamRunning()
    {
        var found = Process.GetProcessesByName("steam");
        foreach (var process in found)
        {
            process.Dispose();
        }

        return found.Length > 0;
    }

    /// <summary>Brings the game's window to the front. Returns false when it has none.</summary>
    public static bool Show(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            var window = process.MainWindowHandle;
            if (window == IntPtr.Zero)
            {
                return false;
            }

            if (IsIconic(window))
            {
                ShowWindow(window, 9);
            }

            return SetForegroundWindow(window);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Brings the window of the first launcher to the front, when a second one was started.</summary>
    public static void ShowOther(Process self)
    {
        foreach (var process in Process.GetProcessesByName(self.ProcessName))
        {
            using (process)
            {
                if (process.Id != self.Id)
                {
                    Show(process.Id);
                }
            }
        }
    }

    public static bool HasWindow(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.MainWindowHandle != IntPtr.Zero;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsSame(string path, string? other) => string.Equals(path, other, StringComparison.OrdinalIgnoreCase);

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static string? PathOf(int processId)
    {
        var handle = OpenProcess(QueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var name = new StringBuilder(32768);
            var length = name.Capacity;
            return QueryFullProcessImageName(handle, 0, name, ref length) ? name.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>Windows reports the real place of a program, even when the folder is reached through a link.</summary>
    private static string? RealPath(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var name = new StringBuilder(32768);
            var length = GetFinalPathNameByHandle(file.SafeFileHandle, name, name.Capacity, 0);
            var found = length > 0 && length < name.Capacity ? name.ToString() : null;
            return found?.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) == true ? @"\\" + found.Substring(8)
                : found?.StartsWith(@"\\?\", StringComparison.Ordinal) == true ? found.Substring(4)
                : found;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(int access, bool inherit, int processId);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetFinalPathNameByHandle(
        Microsoft.Win32.SafeHandles.SafeFileHandle file, StringBuilder name, int length, int flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);
}
