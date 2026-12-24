using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Shows the logs and follows them while the game runs.</summary>
internal partial class LogsPage : SheetPage
{
    private const string VerboseHelp = "Writes down much more. Counts from the next start of the game.";

    private readonly Flow _flow;
    private readonly string _gameFolder;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _doubt = new() { Interval = TimeSpan.FromSeconds(4) };
    private LogView _view = null!;
    private bool _onlyProblems;

    public LogsPage(Flow flow)
    {
        InitializeComponent();
        IsWide = true;
        _flow = flow;
        _gameFolder = flow.Launcher.Game!.FolderPath;
        VerboseSwitch.IsChecked = flow.LoadSettings().IsVerbose;
        VerboseSwitch.Checked += (_, _) => SaveVerbose(true);
        VerboseSwitch.Unchecked += (_, _) => SaveVerbose(false);
        foreach (var (part, kind) in Kinds.Children.Cast<RadioButton>().Zip(Enum.GetValues(typeof(LogKind)).Cast<LogKind>(), (part, kind) => (part, kind)))
        {
            part.Checked += (_, _) => Show(kind);
        }

        FilterButton.Click += (_, _) =>
        {
            _onlyProblems = !_onlyProblems;
            ShowFilter();
        };
        CopyButton.Click += (_, _) => Copy();
        ClearButton.Click += (_, _) => AskOrClear();
        _doubt.Tick += (_, _) => StopAsking();
        FolderButton.Click += (_, _) => _flow.OpenLogFolder(_view.Kind);
        List.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, (_, _) => Copy()));
        List.SelectionChanged += (_, _) => CopyButton.Content = List.SelectedItems.Count > 0 ? "Copy selected" : "Copy";
        List.Loaded += (_, _) => Scroller?.ScrollToEnd();
        _timer.Tick += (_, _) => Follow();
        _timer.Start();
        Show(LogKind.Coop);
    }

    private ScrollViewer? Scroller => List.Template?.FindName("Scroller", List) as ScrollViewer;

    public override void Leave()
    {
        _timer.Stop();
        _doubt.Stop();
    }

    internal void Show(LogKind kind)
    {
        ((RadioButton)Kinds.Children[(int)kind]).IsChecked = true;
        _view = new LogView(kind, LogView.PathOf(kind, _gameFolder));
        _view.Refresh();
        StopAsking();
        ShowAbout();
        List.ItemsSource = _view.Entries;
        ShowFilter();
    }

    private void ShowAbout() =>
        AboutText.Text = _view.Kind switch
        {
            LogKind.Coop => "What the co-op mod did in the last game with co-op",
            LogKind.Launcher => "What this launcher did",
            LogKind.Loader => "What the mod loader did in the last game with co-op",
            _ => "What the game itself wrote in the last game",
        };

    private void ShowFilter()
    {
        CollectionViewSource.GetDefaultView(_view.Entries).Filter = _onlyProblems ? entry => ((LogEntry)entry).IsProblem : null;
        FilterButton.Content = _onlyProblems ? "Show everything" : "Show only problems";
        ShowEmpty();
        Scroller?.ScrollToEnd();
    }

    private void Follow()
    {
        // Someone who scrolled up to read something is left alone.
        var wasAtEnd = Scroller is not { } scroller || scroller.VerticalOffset >= scroller.ScrollableHeight - 1;
        if (!_view.Refresh())
        {
            return;
        }

        ShowEmpty();
        if (wasAtEnd)
        {
            Scroller?.ScrollToEnd();
        }
    }

    private void ShowEmpty()
    {
        EmptyText.Text = List.Items.Count > 0 ? ""
            : _onlyProblems && _view.Entries.Count > 0 ? "No problems in this log."
            : _view.Kind is LogKind.Coop or LogKind.Loader ? "Nothing here yet. Start the game with co-op, and this log fills up while you play."
            : "Nothing here yet.";
        CopyButton.IsEnabled = List.Items.Count > 0;
        ClearButton.IsEnabled = _view.Entries.Count > 0;
    }

    /// <summary>Copies what is selected, or else everything that shows, without anything private.</summary>
    private void Copy()
    {
        var entries = List.SelectedItems.Count > 0
            ? List.Items.Cast<LogEntry>().Where(new System.Collections.Generic.HashSet<object>(List.SelectedItems.Cast<object>()).Contains)
            : List.Items.Cast<LogEntry>();
        var text = Support.MakeScrubber(_flow.Launcher).Clean(string.Join("\r\n", entries));
        CopyButton.Content = Support.CopyText(text) == "Copied" ? "Copied" : "Not copied";
    }

    /// <summary>The first press asks, and the second one within a few seconds clears the log that shows.</summary>
    private void AskOrClear()
    {
        ShowAbout();
        if (_view.Kind != LogKind.Launcher && _flow.Launcher.FindRunningGame() != null)
        {
            AboutText.Text = "The game is still writing this log. Quit it first.";
            return;
        }

        if (!_doubt.IsEnabled)
        {
            ClearButton.Content = "Sure?";
            ClearButton.Style = (Style)FindResource("Button.Danger");
            _doubt.Start();
            return;
        }

        StopAsking();
        try
        {
            _view.Clear();
            if (_view.Kind != LogKind.Launcher)
            {
                LauncherLog.Info("Logs", $"Cleared the {_view.Kind} log");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AboutText.Text = $"Not cleared. Windows reported: {exception.Message}";
        }

        ShowEmpty();
    }

    private void StopAsking()
    {
        _doubt.Stop();
        ClearButton.Content = "Clear";
        ClearButton.Style = (Style)FindResource("Button.Secondary");
    }

    private void SaveVerbose(bool isOn)
    {
        try
        {
            var settings = _flow.LoadSettings();
            settings.IsVerbose = isOn;
            settings.Save(_gameFolder);
            LauncherLog.IsVerbose = isOn;
            LauncherLog.Info("Settings", $"Verbose logging is {(isOn ? "on" : "off")}");
            VerboseText.Text = VerboseHelp;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            VerboseText.Text = $"Not saved. Windows reported: {exception.Message}";
        }
    }
}
