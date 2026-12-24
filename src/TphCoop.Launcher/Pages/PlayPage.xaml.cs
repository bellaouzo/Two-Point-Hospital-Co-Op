using System.Windows;
using System.Windows.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>The first page once co-op is installed.</summary>
internal partial class PlayPage : SheetPage
{
    public PlayPage(Flow flow)
    {
        InitializeComponent();
        var launcher = flow.Launcher;
        var isSteamMissing = launcher.IsSteamCopy && !flow.IsSteamRunning;
        ShowUsualStatus(launcher, flow.IsSteamRunning);
        if (launcher.Install is { State: InstallState.Damaged } damaged)
        {
            ShowBanner(flow, "Co-op needs a repair", HealthCheck.DescribeDamage(damaged), "Repair", "Repairing co-op");
        }
        else if (launcher.ShowsUpdate)
        {
            ShowBanner(flow, $"Update to co-op {launcher.Bundle.Version}", "You and your friend need the same version.", "Update", "Updating co-op");
        }
        else if (isSteamMissing)
        {
            SteamNotice.Message = "Steam isn't running. It opens with the game, so the start takes longer. Friends can't invite you before that.";
        }

        if (Banner.Visibility == Visibility.Visible || isSteamMissing)
        {
            // Less below the choices, because there is more above them.
            Rule.Visibility = SoloText.Visibility = Visibility.Collapsed;
            DockPanel.SetDock(SoloButton, Dock.Left);
        }

        HostButton.Click += (_, _) => flow.Show(new HostPage(flow));
        JoinButton.Click += (_, _) => flow.Show(new JoinPage(flow));
        SoloButton.Click += (_, _) => flow.Start(PlayMode.Solo);
    }

    private void ShowBanner(Flow flow, string title, string text, string button, string workTitle)
    {
        Banner.Visibility = Visibility.Visible;
        BannerTitle.Text = title;
        BannerText.Text = text;
        BannerButton.Content = button;
        BannerButton.Click += (_, _) => flow.Install(workTitle);
    }
}
