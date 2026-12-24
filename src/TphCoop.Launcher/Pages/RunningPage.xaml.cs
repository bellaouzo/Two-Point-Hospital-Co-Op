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

        var address = flow.Launcher.Memory.FriendAddress ?? "";
        ModeText.Text = watcher.Mode switch
        {
            PlayMode.Solo => "This is the normal game, without co-op.",
            PlayMode.AlreadyOpen => "It was open before the launcher.",
            _ => "Co-op is switched on.",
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
                "In the game, choose Co-op, then Host with Steam. To invite your friend, press Esc in your hospital and choose Invite friend.",
            PlayMode.Host => $"In the game, choose Co-op, then {flow.Launcher.HostButton}, and pick the career to play.",
            PlayMode.Join when watcher.IsBySteam => "Now accept your friend's Steam invite. You go straight into their hospital.",
            PlayMode.Join => $"In the game, choose Co-op, then Join by IP address. Your friend's address is {address}, port {flow.LoadSettings().Port}.",
            _ => null,
        };
        CopyButton.Visibility = watcher is { Mode: PlayMode.Join, IsBySteam: false } && address.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CopyButton.Click += (_, _) => CopyButton.Content = Support.CopyText(address);
    }
}
