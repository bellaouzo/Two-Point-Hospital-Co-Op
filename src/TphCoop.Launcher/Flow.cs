using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TphCoop.Core.Launch;
using TphCoop.Launcher.Logic;
using TphCoop.Launcher.Pages;

namespace TphCoop.Launcher;

/// <summary>Decides which page is shown, and does what its buttons ask for.</summary>
internal sealed class Flow
{
    // Long enough to see that something happened. Copying the files takes less.
    private static readonly TimeSpan s_shortestWork = TimeSpan.FromMilliseconds(800);

    // After this time without the game, the player can stop waiting for it.
    private static readonly TimeSpan s_longWait = TimeSpan.FromSeconds(45);

    private readonly MainWindow _window;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private CancellationTokenSource? _work;
    private StartWatcher? _watcher;
    private CoopLog _log = new();
    private StartRequest? _last;
    private string _lastWork = "";
    private bool _closeAfterWork;

    public Flow(MainWindow window, LauncherModel launcher, Func<bool>? isSteamRunning = null)
    {
        _window = window;
        Launcher = launcher;
        IsSteamRunningNow = isSteamRunning ?? RunningGame.IsSteamRunning;
        IsSteamRunning = IsSteamRunningNow();
        window.TabChosen += Open;
        window.MayClose = MayClose;
        _timer.Tick += (_, _) => Look();
    }

    public LauncherModel Launcher { get; }

    public bool IsSteamRunning { get; private set; }

    /// <summary>The friend is connected right now, according to the mod's log.</summary>
    public bool IsFriendConnected => _log.IsConnected;

    private Func<bool> IsSteamRunningNow { get; }

    /// <summary>Starts to follow the game and Steam.</summary>
    public void Begin() => _timer.Start();

    /// <summary>Shows the page that fits what is on this PC right now.</summary>
    public void ShowHome()
    {
        _window.UseTabs(Launcher.IsInstalled);
        _window.Show(MakeHome(), Tab.Home);
    }

    public void Show(SheetPage page) => _window.Show(page, Tab.Home);

    public void ShowStatus(string text, bool needsAttention) => _window.ShowStatus(text, needsAttention);

    public CoopSettings LoadSettings() => CoopSettings.Load(Launcher.Game!.FolderPath);

    public string? PickFolder(string title) => FolderPicker.Pick(_window, title);

    public void ChooseFolder()
    {
        if (PickFolder("Choose the folder that has TPH.exe in it") is { } folder)
        {
            _watcher = null;
            Launcher.ChooseFolder(folder);
            ShowHome();
        }
    }

    /// <summary>Installs, updates or repairs. The title says which.</summary>
    public async void Install(string title)
    {
        _lastWork = title;
        var folder = Launcher.Game!.FolderPath;
        await Work(title, "Adding files to the game folder.", (progress, cancel) => Launcher.Installer.Install(folder, progress, cancel), false);
    }

    public void AskToRemove()
    {
        var dialog = new RemoveDialog(Launcher.Install!);
        dialog.Answered += async (isSure, deleteSettings) =>
        {
            _window.CloseDialog();
            if (isSure)
            {
                // Saves what is still in the boxes, so that nothing writes to the folder afterwards.
                _window.Page?.Leave();
                var folder = Launcher.Game!.FolderPath;
                await Work("Removing co-op", "Taking the files out of the game folder.", (_, _) => Launcher.Installer.Remove(folder, deleteSettings), true);
            }
        };
        _window.ShowDialog(dialog);
    }

    /// <summary>Starts the game, after a last look at the files.</summary>
    /// <param name="request">What the mod should do, or null for the game without co-op.</param>
    public async void Start(StartRequest? request)
    {
        var mode = request == null ? PlayMode.Solo : request.Mode == StartMode.Host ? PlayMode.Host : PlayMode.Join;
        var isBySteam = request is { IsBySteam: true };
        await Task.Run(Launcher.Refresh);
        if (Launcher.Game is not { Problem: GameProblem.None } || (mode != PlayMode.Solo && !Launcher.IsInstalled))
        {
            ShowHome();
            return;
        }

        if (mode != PlayMode.Solo && (Launcher.Install!.State == InstallState.Damaged || Launcher.Install.Damaged.Count > 0))
        {
            Show(new TroublePage(this, Trouble.ForDamage(Launcher.Install)));
            return;
        }

        _last = request;
        _watcher = null;
        if (Launcher.FindRunningGame() != null)
        {
            Look();
            return;
        }

        try
        {
            var watcher = new StartWatcher(mode, DateTime.UtcNow, Launcher.Memory.StartSeconds, isBySteam);
            LauncherLog.Info("Start", $"{mode}, {(isBySteam ? "Steam invite" : "no Steam invite")}, game started {(Launcher.IsSteamCopy ? "through Steam" : "directly")}");
            Launcher.LeaveRequest(request);
            Launcher.StartGame(withCoop: mode != PlayMode.Solo);
            Watch(watcher);
        }
        catch (Win32Exception exception)
        {
            LauncherLog.Problem("Start", $"Windows did not start the game: {exception.Message}");
            Show(new TroublePage(this, Trouble.ForStart(Launcher.IsSteamCopy)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LauncherLog.Problem("Start", "Windows did not let the launcher write the choice for the mod");
            Show(new TroublePage(this, Trouble.ForRequest(exception.Message)));
        }
    }

    /// <summary>What the player asked for, in one sentence.</summary>
    public string Describe(StartWatcher watcher) => watcher.Mode switch
    {
        PlayMode.Host when _last is { Mode: StartMode.Host } host => $"Hosting career slot {host.Slot + 1}.",
        PlayMode.Join => "Joining your friend.",
        _ => "Co-op is switched on.",
    };

    /// <summary>Follows a start from now on.</summary>
    internal void Watch(StartWatcher watcher)
    {
        _watcher = watcher;
        _log = CoopLog.Of(Launcher.Game!.FolderPath, watcher.StartedUtc);
        _log.Refresh();
        ShowHome();
    }

    public void ShowGame()
    {
        if (Launcher.FindRunningGame() is { } game)
        {
            RunningGame.Show(game);
        }
    }

    public void OpenLogs()
    {
        if (Launcher.IsInstalled)
        {
            Open(Tab.Logs);
        }
        else if (!Support.OpenLogs(Launcher.Game?.FolderPath))
        {
            ShowStatus("There are no logs yet", needsAttention: true);
        }
    }

    public void OpenLogFolder(LogKind kind) =>
        Support.OpenFolder(Path.GetDirectoryName(LogView.PathOf(kind, Launcher.Game!.FolderPath))!);

    public void Do(TroubleAction action)
    {
        switch (action)
        {
            case TroubleAction.CheckAgain:
                Launcher.Refresh();
                ShowHome();
                break;
            case TroubleAction.ChooseFolder:
                ChooseFolder();
                break;
            case TroubleAction.TryInstallAgain:
                Install(_lastWork);
                break;
            case TroubleAction.Repair:
                Install("Repairing co-op");
                break;
            case TroubleAction.OpenLogs:
                OpenLogs();
                break;
            case TroubleAction.StartAgain:
                Start(_last);
                break;
            case TroubleAction.ChangeAddress:
                Show(new JoinPage(this));
                break;
            case TroubleAction.OpenHelp:
                Open(Tab.Help);
                break;
            default:
                ShowHome();
                break;
        }
    }

    private void Open(Tab tab)
    {
        if (tab == Tab.Home)
        {
            ShowHome();
            return;
        }

        if (tab == Tab.Help)
        {
            Launcher.Refresh();
            IsSteamRunning = IsSteamRunningNow();
        }

        _window.UseTabs(Launcher.IsInstalled);
        _window.Show(tab == Tab.Help ? new HelpPage(this) : tab == Tab.Logs ? new LogsPage(this) : new SettingsPage(this), tab);
    }

    private SheetPage MakeHome()
    {
        if (_watcher is { Phase: StartPhase.Open } open)
        {
            return new RunningPage(this, open);
        }

        if (_watcher is { } watcher)
        {
            return MakeStartPage(watcher);
        }

        return Launcher switch
        {
            { Game: null } => new FindGamePage(this),
            { Game.Problem: not GameProblem.None } => new TroublePage(this, Trouble.ForGame(Launcher.Game!)!),
            { Install.State: InstallState.OtherLoader } => new TroublePage(this, Trouble.ForOtherLoader(Launcher.Game!)),
            { IsInstalled: false } => new InstallPage(this),
            _ => new PlayPage(this),
        };
    }

    private WorkingPage MakeStartPage(StartWatcher starting)
    {
        var mode = starting.Mode;
        var next = mode == PlayMode.Solo ? "This is the normal game, without co-op." : Describe(starting);
        var names = mode == PlayMode.Host ? RoomNames.YouHost : mode == PlayMode.Join ? RoomNames.FriendHosts : RoomNames.None;
        var page = new WorkingPage("Starting the game", $"{next} This usually takes about half a minute.", mode == PlayMode.Solo ? "together" : "waiting", names, "Starting");
        page.StopButton.Click += (_, _) =>
        {
            _watcher = null;
            ShowHome();
        };
        ShowProgress(page);
        return page;
    }

    private void ShowProgress(WorkingPage page)
    {
        var watcher = _watcher!;
        var isWaiting = watcher.Phase == StartPhase.Waiting;
        page.Show(watcher.Progress(DateTime.UtcNow), isWaiting && Launcher.IsSteamCopy ? "Waiting for Steam" : "Loading Two Point Hospital");
        if (isWaiting && DateTime.UtcNow - watcher.StartedUtc > s_longWait)
        {
            page.StopButton.Visibility = System.Windows.Visibility.Visible;
        }
    }

    /// <summary>Follows the game and Steam. Runs once a second.</summary>
    private void Look()
    {
        if (_work != null || Launcher.Game == null)
        {
            return;
        }

        var game = Launcher.FindRunningGame();

        // These pages stay until the player leaves them. Only "The game is still open" is over once the game closes.
        var mayChange = _window.Page is not (SettingsPage or LogsPage or HelpPage) && (_window.Page is not TroublePage || game == null);
        if (_watcher == null && game != null && Launcher.IsInstalled)
        {
            _watcher = new StartWatcher(PlayMode.AlreadyOpen, DateTime.UtcNow, 0);
            _log = new CoopLog();
        }

        if (_watcher != null)
        {
            Follow(_watcher, game, mayChange);
            return;
        }

        var isSteamRunning = IsSteamRunningNow();
        if (isSteamRunning != IsSteamRunning)
        {
            IsSteamRunning = isSteamRunning;
            if (_window.Page is PlayPage)
            {
                ShowHome();
            }
        }
    }

    private void Follow(StartWatcher watcher, int? game, bool mayChange)
    {
        var before = (watcher.Phase, watcher.IsCoopMissing, watcher.OffReason, _log.IsConnected);
        if (watcher.Mode is PlayMode.Host or PlayMode.Join)
        {
            _log.Refresh();
        }

        watcher.Update(DateTime.UtcNow, game != null, game != null && RunningGame.HasWindow(game.Value), _log);
        if (before.Phase != watcher.Phase)
        {
            LauncherLog.Info("Game", $"{before.Phase} to {watcher.Phase} after {(DateTime.UtcNow - watcher.StartedUtc).TotalSeconds:0} seconds");
        }

        if (watcher.IsCoopMissing && !before.IsCoopMissing)
        {
            LauncherLog.Problem("Game", "Co-op did not start with the game");
        }

        if (watcher.Phase is StartPhase.Closed or StartPhase.DidNotOpen)
        {
            _watcher = null;
            Launcher.Refresh();
        }
        else if (watcher.Phase == StartPhase.Open && before.Phase != StartPhase.Open && _log.HasMenu)
        {
            Launcher.Memory.StartSeconds = (DateTime.UtcNow - watcher.StartedUtc).TotalSeconds;
            Launcher.Memory.Save();
        }

        if (!mayChange)
        {
            return;
        }

        if (watcher.Phase == StartPhase.DidNotOpen)
        {
            Show(new TroublePage(this, Trouble.ForStart(Launcher.IsSteamCopy)));
        }
        else if (watcher is { Phase: StartPhase.Closed, Mode: PlayMode.Join } && _log.JoinProblem != null)
        {
            Show(new TroublePage(this, Trouble.ForJoin(_log, watcher.IsBySteam, Launcher.Memory.FriendAddress ?? "", LoadSettings().Port)));
        }
        else if (watcher.Phase is StartPhase.Waiting or StartPhase.Loading && _window.Page is WorkingPage page)
        {
            ShowProgress(page);
        }
        else if (before != (watcher.Phase, watcher.IsCoopMissing, watcher.OffReason, _log.IsConnected) || _window.Page is not RunningPage)
        {
            ShowHome();
        }
    }

    /// <summary>Changes files in the game folder while a page shows how far it is.</summary>
    private async Task Work(string title, string text, Action<IProgress<InstallProgress>, CancellationToken> work, bool isRemoving)
    {
        var page = new WorkingPage(title, text, "building");
        var progress = new Progress<InstallProgress>(step =>
            page.Show((double)step.Done / step.Total, $"{step.Done} of {step.Total} files"));
        using var cancel = new CancellationTokenSource();
        _work = cancel;
        _window.Show(page, Tab.Home);
        _window.AreTabsLocked = true;
        Trouble? trouble = null;
        try
        {
            var shortest = Task.Delay(s_shortestWork);
            await Task.Run(() => work(progress, cancel.Token));
            LauncherLog.Info("Files", $"{title}: done");
            await shortest;
        }
        catch (OperationCanceledException)
        {
            // The window is closing, and everything is as it was.
        }
        catch (InstallException exception)
        {
            trouble = Trouble.ForInstall(exception, isRemoving);
            LauncherLog.Problem("Files", $"{title}: {exception.Problem}. {(exception.IsRestored ? "Nothing was changed" : "Not everything could be put back")}");
        }
        finally
        {
            _work = null;
            _window.AreTabsLocked = false;
        }

        if (_closeAfterWork)
        {
            _window.Close();
            return;
        }

        await Task.Run(Launcher.Refresh);
        if (trouble == null)
        {
            ShowHome();
            return;
        }

        _window.UseTabs(Launcher.IsInstalled);
        Show(new TroublePage(this, trouble));
    }

    private bool MayClose()
    {
        if (_work == null)
        {
            return true;
        }

        _closeAfterWork = true;
        _work.Cancel();
        return false;
    }
}
