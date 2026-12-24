using System.Windows;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>The game is open. Says how it goes on in there.</summary>
internal partial class RunningPage : SheetPage
{
    public RunningPage(Flow flow, StartWatcher watcher)
    {
        InitializeComponent();
        var isTogether = watcher.Mode is PlayMode.Host or PlayMode.Join;
        Scene = isTogether ? "waiting" : "together";
        Names = watcher.Mode == PlayMode.Host ? RoomNames.YouHost : watcher.Mode == PlayMode.Join ? RoomNames.FriendHosts : RoomNames.None;
        Status = "Game running";
        ShowButton.Click += (_, _) => flow.ShowGame();

        ModeText.Text = watcher.Mode switch
        {
            PlayMode.Solo => "This is the normal game, without co-op.",
            PlayMode.AlreadyOpen => "It was open before the launcher.",
            _ => flow.Describe(watcher),
        };
        if (watcher.IsCoopMissing || watcher.OffReason != null)
        {
            NeedsAttention = true;
            Status = "Co-op is off";
            Scene = "closed";
            Names = RoomNames.None;
            ModeText.Text = "But co-op did not start with it.";
            NextNotice.Kind = NoticeKind.Problem;
            NextNotice.Message = watcher.OffReason ?? "Quit the game and start it from here again. If that doesn't help, make a bug report on the Help page.";
            return;
        }

        if (flow.IsFriendConnected)
        {
            Scene = "together";
            Status = "Connected with your friend";
            TitleText.Text = "You are connected";
            NextNotice.Kind = NoticeKind.Done;
            NextNotice.Message = watcher.Mode == PlayMode.Host
                ? "Your friend is in your hospital whenever it is open."
                : "You are in your friend's hospital whenever it is open.";
            return;
        }

        NextNotice.Message = watcher.Mode switch
        {
            PlayMode.Host when watcher.IsBySteam =>
                "Open a hospital on the map. To invite your friend, press Esc in it and choose Invite friend.",
            PlayMode.Host => "Open a hospital on the map. Your friend comes in once it is open.",
            PlayMode.Join when watcher.IsBySteam => "Now accept your friend's Steam invite. You go straight into their hospital.",
            PlayMode.Join => "The game connects by itself. You go into your friend's hospital as soon as it is open.",
            _ => null,
        };
        if (watcher is { Mode: PlayMode.Host, IsBySteam: false } && LocalNetwork.FindAddress() is { } address)
        {
            CopyButton.Visibility = Visibility.Visible;
            CopyButton.Click += (_, _) => CopyButton.Content = Support.CopyText(FriendAddress.Join(address, flow.LoadSettings().Port));
        }
    }
}
