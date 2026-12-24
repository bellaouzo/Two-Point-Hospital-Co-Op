using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using TphCoop.Core;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher;

internal partial class App : Application
{
    private const string OneAtATime = @"Local\TphCoop.Launcher";

    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnError;
#if DEBUG
        if (Development.RenderTool.TryRun(e.Args))
        {
            return;
        }
#endif

        // Two launchers could change the same files at the same time.
        _mutex = new Mutex(true, OneAtATime, out var isFirst);
        if (!isFirst)
        {
            RunningGame.ShowOther(System.Diagnostics.Process.GetCurrentProcess());
            Shutdown();
            return;
        }

        var launcher = new LauncherModel(Bundle.Load(), Steam.FromRegistry(), LauncherMemory.Load(LauncherMemory.DefaultPath));
        launcher.Refresh();
        LauncherLog.Open(LauncherLog.DefaultPath);
        LauncherLog.IsVerbose = launcher.IsInstalled && CoopSettings.Load(launcher.Game!.FolderPath).IsVerbose;
        LauncherLog.Info("Launcher", $"Launcher {ModInfo.Version} opened. {Describe(launcher)}");
        var window = new MainWindow();
        var flow = new Flow(window, launcher);
        MainWindow = window;
        flow.ShowHome();
        window.Show();
        flow.Begin();
    }

    private static string Describe(LauncherModel launcher) =>
        launcher.Game == null ? "No game found"
        : $"Game {launcher.Game.Version}, {launcher.Game.Problem}, {(launcher.IsSteamCopy ? "through Steam" : "not through Steam")}. Co-op: {launcher.Install?.State}";

    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LauncherLog.Problem("Launcher", e.Exception.ToString());
        MessageBox.Show($"Something went wrong in the launcher: {e.Exception.Message}\n\nA bug report on the Help page has the details.", "Two Point Hospital Co-op");
        e.Handled = MainWindow is { IsLoaded: true };
        if (!e.Handled)
        {
            Shutdown(1);
        }
    }
}
