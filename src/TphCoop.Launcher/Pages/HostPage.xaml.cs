using System.Windows;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Gets everything ready to host, and starts the game.</summary>
internal partial class HostPage : SheetPage
{
    private readonly SettingsEditor _editor;
    private readonly string _hostButton;
    private readonly string? _address = LocalNetwork.FindAddress();

    public HostPage(Flow flow)
    {
        InitializeComponent();
        _hostButton = flow.Launcher.HostButton;
        Scene = "waiting";
        Names = RoomNames.YouHost;
        ShowUsualStatus(flow.Launcher, flow.IsSteamRunning);
        _editor = new SettingsEditor(flow, null, PortField, PasswordField);
        _editor.Edited += ShowWay;
        WayPart.Visibility = flow.Launcher.IsSteamCopy ? Visibility.Visible : Visibility.Collapsed;
        Way.IsSteam = flow.Launcher.UsesSteam;
        Way.Changed += (_, _) =>
        {
            flow.Launcher.RememberWay(Way.IsSteam);
            ShowWay();
        };
        CopyButton.Visibility = _address == null ? Visibility.Collapsed : Visibility.Visible;
        CopyButton.Click += (_, _) =>
            CopyButton.Content = _editor.Save() ? Support.CopyText(FriendAddress.Join(_address!, _editor.Settings.Port)) : "Fix the port first";
        BackButton.Click += (_, _) => flow.ShowHome();
        StartButton.Click += (_, _) =>
        {
            if (Way.IsSteam || _editor.Save())
            {
                flow.Start(PlayMode.Host, Way.IsSteam);
            }
        };
        ShowWay();
    }

    public override void Leave() => _editor.Save();

    private void ShowWay()
    {
        AddressPart.Visibility = Way.IsSteam ? Visibility.Collapsed : Visibility.Visible;
        AddressNotice.Message = (_address == null
                ? "Your friend enters your IP address."
                : $"On the same network, your friend enters {_address}.") + " Over the internet, your router has to forward the port.";
        NextText.Text = Way.IsSteam
            ? "In the game, choose Co-op, then Host with Steam. Once your hospital is open, press Esc and choose Invite friend."
            : $"In the game, choose Co-op, then {_hostButton}.";
    }
}
