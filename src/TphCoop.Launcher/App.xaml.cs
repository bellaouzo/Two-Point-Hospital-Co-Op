using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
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
        var window = new MainWindow();
        var flow = new Flow(window, launcher);
        MainWindow = window;
        flow.ShowHome();
        window.Show();
        flow.Begin();
    }

    private void OnError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LauncherMemory.DefaultErrorLog)!);
            File.AppendAllText(LauncherMemory.DefaultErrorLog, $"{DateTime.UtcNow:s}Z {e.Exception}\r\n\r\n");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The message below still says what happened.
        }

        MessageBox.Show($"Something went wrong in the launcher: {e.Exception.Message}\n\nA bug report on the Help page has the details.", "Two Point Hospital Co-op");
        e.Handled = MainWindow is { IsLoaded: true };
        if (!e.Handled)
        {
            Shutdown(1);
        }
    }
}
