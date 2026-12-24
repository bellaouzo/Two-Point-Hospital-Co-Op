using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Shows what is wrong, and makes a bug report.</summary>
internal partial class HelpPage : SheetPage
{
    private readonly Flow _flow;
    private string? _report;

    public HelpPage(Flow flow)
    {
        InitializeComponent();
        _flow = flow;
        var game = flow.Launcher.Game;
        Scene = game == null ? "plot"
            : game.Problem != GameProblem.None || flow.Launcher.Install?.State == InstallState.OtherLoader ? "closed"
            : flow.Launcher.IsInstalled ? "together" : "blueprint";
        ShowUsualStatus(flow.Launcher, flow.IsSteamRunning);
        var lines = HealthCheck.Run(flow.Launcher, flow.IsSteamRunning);
        TitleText.Text = HealthCheck.Title(lines);
        Fill(Checks, lines);
        ReportButton.Click += async (_, _) => await MakeReport();
        ShowButton.Click += (_, _) => Support.ShowFile(_report!);
        LogsButton.Click += (_, _) => _flow.OpenLogs();
    }

    internal async Task MakeReport(string? folder = null)
    {
        ReportButton.IsEnabled = false;
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var target = folder ?? desktop;
        try
        {
            var report = Support.PrepareReport(_flow.Launcher, _flow.IsSteamRunning);
            _report = await Task.Run(() => report.Save(target));
            var place = target == desktop ? "to your desktop as " + Path.GetFileName(_report) : "as " + _report;
            ShowResult(NoticeKind.Done, $"Bug report saved {place}. Send it with a few words about what happened.");
            AboutText.Visibility = ReportButton.Visibility = Visibility.Collapsed;
            ShowButton.Visibility = Visibility.Visible;
            Keyboard.Focus(ShowButton);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ReportButton.IsEnabled = true;
            if (folder == null && _flow.PickFolder("Where should the bug report go?") is { } other)
            {
                await MakeReport(other);
                return;
            }

            ShowResult(NoticeKind.Problem, $"The bug report was not saved. Windows reported: {exception.Message}");
        }
    }

    private void ShowResult(NoticeKind kind, string message)
    {
        Result.Kind = kind;
        Result.Message = message;
    }
}
