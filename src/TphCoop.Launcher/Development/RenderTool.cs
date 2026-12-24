#if DEBUG
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TphCoop.Launcher.Logic;
using TphCoop.Launcher.Pages;

namespace TphCoop.Launcher.Development;

/// <summary>
/// Makes a picture of every page, to compare with the design: --render &lt;output folder&gt; &lt;work folder&gt;. The work folder needs
/// "game", a made-up game folder with the real Assembly-CSharp.dll. The pages show what the real code finds there.
/// </summary>
internal sealed class RenderTool
{
    private readonly string _output;
    private readonly string _work;
    private readonly string _game;
    private readonly string _steam;
    private bool _isSteamRunning = true;
    private int? _runningGame;
    private MainWindow _window = null!;
    private Flow _flow = null!;
    private string _suffix = "";
    private double _scale = 1;

    private RenderTool(string output, string work)
    {
        _output = Path.GetFullPath(output);
        _work = Path.GetFullPath(work);
        _steam = Path.Combine(_work, "SteamLibrary");
        _game = Path.Combine(_steam, "steamapps", "common", "TwoPointHospital");
    }

    public static bool TryRun(string[] arguments)
    {
        if (arguments.Length != 3 || arguments[0] != "--render")
        {
            return false;
        }

        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        _ = new RenderTool(arguments[1], arguments[2]).Run();
        return true;
    }

    private async Task Run()
    {
        try
        {
            Directory.CreateDirectory(_output);
            foreach (var (width, height, scale, suffix) in new[] { (960, 600, 1.0, ""), (960, 600, 2.0, "@2x"), (760, 480, 1.0, "-small"), (1400, 900, 1.0, "-large") })
            {
                (_scale, _suffix) = (scale, suffix);
                MakeGame();
                await RenderAll(width, height);
            }
        }
        catch (Exception exception)
        {
            File.WriteAllText(Path.Combine(_output, "error.txt"), exception.ToString());
        }

        Application.Current.Shutdown();
    }

    /// <summary>A Steam folder that only exists for this, with a game that is not installed yet.</summary>
    private void MakeGame()
    {
        if (Directory.Exists(_steam))
        {
            Directory.Delete(_steam, true);
        }

        CopyFolder(Path.Combine(_work, "game"), _game);
        File.WriteAllText(Path.Combine(_steam, "steam.exe"), "");
        foreach (var (slot, days) in new[] { (1, 0), (2, 12) })
        {
            var career = Path.Combine(_work, "careers", Steam.FindAccount().ToString(System.Globalization.CultureInfo.InvariantCulture), "Saves", $"Slot{slot}", "career.csav");
            Directory.CreateDirectory(Path.GetDirectoryName(career)!);
            File.WriteAllText(career, "");
            File.SetLastWriteTime(career, DateTime.Now.AddDays(-days));
        }

        File.WriteAllText(
            Path.Combine(_steam, "steamapps", $"appmanifest_{Steam.GameId}.acf"), "\"AppState\" { \"installdir\" \"TwoPointHospital\" }");
    }

    private LauncherModel MakeLauncher(params string[] steamFolders)
    {
        var memory = LauncherMemory.Load(Path.Combine(_work, "launcher.json"));
        memory.GameFolder = null;
        memory.FriendAddress = "192.168.1.20";
        memory.IsByAddress = false;
        memory.Slot = null;
        var launcher = new LauncherModel(Bundle.Load(), new Steam(steamFolders), memory, _ => _runningGame, Path.Combine(_work, "careers"));
        launcher.Refresh();
        return launcher;
    }

    private void Use(LauncherModel launcher) => _flow = new Flow(_window, launcher, () => _isSteamRunning);

    private async Task RenderAll(int width, int height)
    {
        _window = new MainWindow
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = 0, ShowInTaskbar = false, ShowActivated = false, Width = width, Height = height,
        };

        // Whoever uses the PC meanwhile keeps the keyboard. Windows never gives it to a disabled window.
        _window.SourceInitialized += (_, _) => EnableWindow(new System.Windows.Interop.WindowInteropHelper(_window).Handle, false);
        _window.Show();

        Use(MakeLauncher());
        _flow.ShowHome();
        await Save("02 Game not found");
        _flow.Do(TroubleAction.OpenHelp);
        await Save("x Help without a game");

        var launcher = MakeLauncher(_steam);
        Use(launcher);
        _flow.ShowHome();
        await Save("01 First start");
        await RenderWrongGames();
        await RenderInstall(launcher);
        await RenderPlay(launcher);
        await RenderGame(launcher);
        await RenderSettings(launcher);
        await RenderUpdateAndDamage(launcher);
        _window.Close();
    }

    private async Task RenderWrongGames()
    {
        var version = Path.Combine(_game, "version.txt");
        var right = File.ReadAllText(version);
        File.WriteAllText(version, "1.28.61+2021-11-10.1000");
        Use(MakeLauncher(_steam));
        _flow.ShowHome();
        await Save("03 Wrong version");
        File.WriteAllText(version, right);

        var foreign = Path.Combine(_game, "winhttp.dll");
        File.WriteAllText(foreign, "another loader");
        Use(MakeLauncher(_steam));
        _flow.ShowHome();
        await Save("x Other loader");
        File.Delete(foreign);
    }

    private async Task RenderInstall(LauncherModel launcher)
    {
        Use(launcher);
        _runningGame = 1;
        try
        {
            launcher.Installer.Install(_game);
        }
        catch (InstallException exception)
        {
            _flow.Show(new TroublePage(_flow, Trouble.ForInstall(exception)));
            await Save("19 Install failed");
        }

        _runningGame = null;
        var page = new WorkingPage("Building your co-op wing", "Adding files to the game folder.", "building");
        _flow.Show(page);
        launcher.Installer.Install(_game, new StopAt(0.6, page));
        await Save("04 Installing");
        launcher.Refresh();
        new CoopSettings { Name = "Player One", Password = "secret" }.Save(_game);
    }

    private async Task RenderPlay(LauncherModel launcher)
    {
        Use(launcher);
        _flow.ShowHome();
        await Save("05 Play");
        var host = new HostPage(_flow);
        _flow.Show(host);
        await Save("06 Host");
        host.Way.IsSteam = false;
        await Save("07 Host by IP address");

        // The made-up Steam cannot start anything, but the choice for the mod has to be there.
        ((System.Windows.Controls.RadioButton)host.SlotPart.Children[1]).IsChecked = true;
        host.StartButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        for (var i = 0; i < 50 && _window.Page == host; i++)
        {
            await Task.Delay(100);
        }

        var request = Core.Launch.StartRequest.Take(Path.Combine(_game, Core.Launch.StartRequest.RelativePath), DateTime.UtcNow);
        Check(request is { Mode: Core.Launch.StartMode.Host, IsBySteam: false, Slot: 1, IsNewCareer: false }, "The choice did not arrive.");
        await Save("x Game did not open");
        var join = new JoinPage(_flow);
        _flow.Show(join);
        await Save("09 Join by IP address");
        join.AddressField.Text = "192.168.1.20:7000";
        join.Leave();
        Check(join.AddressField.Text == "192.168.1.20" && join.PortField.Text == "7000", "The address was not taken apart.");
        join.PortField.Text = "28018";
        join.AddressField.Problem = "Enter your friend's address.";
        join.PortField.Problem = "A number from 1 to 65535";
        await Save("x Join with mistakes");
        join.Way.IsSteam = true;
        await Save("08 Join");
        _isSteamRunning = false;
        Use(launcher);
        _flow.ShowHome();
        await Save("18 Play without Steam");
        _isSteamRunning = true;
        Use(launcher);
    }

    private async Task RenderGame(LauncherModel launcher)
    {
        const string Menu = "2026-12-24T09:13:39.245Z client Info    [Startup] Main menu reached, 31.2 seconds after the start\n";
        var now = DateTime.UtcNow;
        var start = new StartWatcher(PlayMode.Host, now.AddSeconds(-10), 35, isBySteam: true);
        start.Update(now, true, false, new CoopLog());
        _flow.Watch(start);
        await Save("10 Starting");
        start.Update(now, true, true, CoopLog.Parse(Menu));
        _flow.Watch(start);
        await Save("11 Game running");

        var join = new StartWatcher(PlayMode.Join, now, 35);
        join.Update(now, true, true, CoopLog.Parse(Menu));
        _flow.Watch(join);
        await Save("x Game running, joining");
        MakeLogs();
        start = new StartWatcher(PlayMode.Host, now.AddMinutes(-1), 35, isBySteam: true);
        start.Update(now, true, true, CoopLog.Parse(Menu));
        _flow.Watch(start);
        await Save("20 Connected");
        var missing = new StartWatcher(PlayMode.Join, now, 35);
        missing.Update(now, true, true, new CoopLog());
        missing.Update(now.AddMinutes(1), true, true, new CoopLog());
        _flow.Watch(missing);
        await Save("x Co-op did not start");

        var invited = new StartWatcher(PlayMode.Join, now, 35, isBySteam: true);
        invited.Update(now, true, true, CoopLog.Parse(Menu));
        _flow.Watch(invited);
        await Save("x Game running, invited");

        Use(launcher);
        const string End = "2026-12-24T09:14:02.000Z client Info    [Session] Ended ";
        _flow.Show(new TroublePage(_flow, Trouble.ForJoin(CoopLog.Parse(End + "(NoAnswer): Nobody answered."), false, "192.168.1.20", 28018)));
        await Save("12 Could not connect");
        _flow.Show(new TroublePage(_flow, Trouble.ForJoin(
            CoopLog.Parse(End + "(Refused): The password is wrong. Ask your friend for the right one."), false, "192.168.1.20", 28018)));
        await Save("x Refused");
    }

    private void MakeLogs()
    {
        var text = new StringBuilder();
        void Line(string role, string level, string system, string message) =>
            text.Append(Core.Diagnostics.LogLine.Format(DateTime.UtcNow, role, level, system, message)).Append('\n');
        Line("solo", "Info", "Startup", "Two Point Hospital Co-op 0.1.0, build cd002158");
        Line("solo", "Info", "Startup", "Verbose logging is on");
        Line("solo", "Debug", "Startup", "Settings: skip intro True, port 28018, name set, password empty");
        Line("solo", "Info", "Startup", "The start took 11.8 seconds");
        Line("solo", "Info", "Startup", "Main menu reached");
        Line("host", "Info", "Session", "Waiting for a player");
        Line("host", "Debug", "Traffic", "Connection open");
        Line("host", "Debug", "Traffic", "Received Hello, 180 bytes");
        Line("host", "Warning", "Session", "Bad data: This line only shows what a warning looks like");
        Line("host", "Error", "General", "SomePatch failed: System.InvalidOperationException: This only shows an error\n  at TphCoop.Plugin.SomePatch.Postfix ()");
        Line("host", "Info", "Session", "Joined, session 6c6d9889");
        Line("host", "Info", "Snapshot", "Hospital 901: 347 KB in 193 ms, career: 36 KB in 19 ms");
        Line("host", "Debug", "Traffic", "Last 10 seconds: sent Main 2 (14 bytes), Movement 20 (100 bytes), Bulk 7 (391220 bytes). Received Movement 20 (100 bytes)");
        Line("host", "Info", "Sharing", "The friend is in the hospital");
        File.WriteAllText(Path.Combine(_game, CoopLog.RelativePath), text.ToString());
    }

    private async Task RenderSettings(LauncherModel launcher)
    {
        _window.Show(new SettingsPage(_flow), Tab.Settings);
        await Save("14 Settings");
        _window.Scroller.ScrollToEnd();
        await Save("x Settings, end");
        _window.Scroller.ScrollToTop();
        _flow.AskToRemove();
        await Save("15 Remove co-op");
        _window.CloseDialog();
        _flow.Do(TroubleAction.OpenLogs);
        await Save("21 Logs");
        var logs = (LogsPage)_window.Page!;
        File.AppendAllText(
            Path.Combine(_game, CoopLog.RelativePath), Core.Diagnostics.LogLine.Format(DateTime.UtcNow, "host", "Info", "Session", "A line that came later") + "\n");
        await Task.Delay(1100);
        await Save("x Logs, a new line");
        logs.VerboseSwitch.IsChecked = true;
        Check(CoopSettings.Load(_game).IsVerbose, "The switch did not save.");
        logs.VerboseSwitch.IsChecked = false;
        Check(!CoopSettings.Load(_game).IsVerbose, "The switch did not save.");
        logs.FilterButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Check(logs.List.Items.Count == 2, "The filter does not show the two problems.");
        await Save("x Logs, only problems");
        var press = new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent);
        logs.FilterButton.RaiseEvent(press);
        logs.ClearButton.RaiseEvent(press);
        Check(logs.List.Items.Count > 0, "One press must not clear the log.");
        await Save("x Logs, about to clear");
        logs.ClearButton.RaiseEvent(press);
        Check(logs.List.Items.Count == 0, "The log was not cleared.");
        await Save("x Logs, cleared");
        logs.Show(LogKind.Loader);
        await Save("x Logs, nothing yet");
        File.Delete(Path.Combine(_game, CoopLog.RelativePath));
        _flow.Do(TroubleAction.OpenHelp);
        await Save("16 Help");
        await ((HelpPage)_window.Page!).MakeReport(_output);
        await Save("17 Help with a problem");
    }

    private async Task RenderUpdateAndDamage(LauncherModel launcher)
    {
        File.Delete(Path.Combine(_game, "winhttp.dll"));
        launcher.Refresh();
        _flow.ShowHome();
        await Save("x Damaged");
        _flow.Do(TroubleAction.OpenHelp);
        await Save("x Help, damaged");
        launcher.Installer.Install(_game);

        var list = Path.Combine(_game, InstallList.RelativePath);
        File.WriteAllText(list, File.ReadAllText(list).Replace($"\"version\": \"{launcher.Bundle.Version}\"", "\"version\": \"0.0.9\""), new UTF8Encoding(false));
        launcher.Refresh();
        _flow.ShowHome();
        await Save("13 Update available");
    }

    private static void Check(bool isRight, string problem)
    {
        if (!isRight)
        {
            throw new InvalidOperationException(problem);
        }
    }

    private async Task Save(string name)
    {
        // Long enough for the fade between two pages.
        await Task.Delay(200);
        await _window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        var picture = new RenderTargetBitmap(
            (int)(_window.Root.ActualWidth * _scale), (int)(_window.Root.ActualHeight * _scale), 96 * _scale, 96 * _scale,
            System.Windows.Media.PixelFormats.Pbgra32);
        picture.Render(_window.Root);
        var file = new PngBitmapEncoder();
        file.Frames.Add(BitmapFrame.Create(picture));
        using var stream = File.Create(Path.Combine(_output, $"{name}{_suffix}.png"));
        file.Save(stream);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool EnableWindow(IntPtr window, bool isEnabled);

    private static void CopyFolder(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, file.Substring(from.TrimEnd('\\').Length + 1));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>Leaves the page as it was at some point of a real installation.</summary>
    private sealed class StopAt(double share, WorkingPage page) : IProgress<InstallProgress>
    {
        public void Report(InstallProgress value)
        {
            var now = (double)value.Done / value.Total;
            if (now <= share)
            {
                page.Show(now, $"{value.Done} of {value.Total} files");
            }
        }
    }
}
#endif
