using System.Windows;
using TphCoop.Core.Launch;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Gets everything ready to join a friend, and starts the game.</summary>
internal partial class JoinPage : SheetPage
{
    private readonly Flow _flow;
    private readonly SettingsEditor _editor;

    public JoinPage(Flow flow)
    {
        InitializeComponent();
        _flow = flow;
        Scene = "waiting";
        Names = RoomNames.FriendHosts;
        ShowUsualStatus(flow.Launcher, flow.IsSteamRunning);
        AddressField.Text = flow.Launcher.Memory.FriendAddress ?? "";
        _editor = new SettingsEditor(flow, null, PortField, PasswordField);
        AddressField.LostKeyboardFocus += (_, _) => SplitAddress();
        AddressField.Changed += (_, _) => AddressField.Problem = null;
        Way.Visibility = flow.Launcher.IsSteamCopy ? Visibility.Visible : Visibility.Collapsed;
        Way.IsSteam = flow.Launcher.UsesSteam;
        Way.Changed += (_, _) =>
        {
            flow.Launcher.RememberWay(Way.IsSteam);
            ShowWay();
        };
        BackButton.Click += (_, _) => flow.ShowHome();
        StartButton.Click += (_, _) => Start();
        ShowWay();
    }

    public override Field? FirstField => Way.IsSteam ? null : AddressField;

    public override void Leave()
    {
        SplitAddress();
        _editor.Save();
        _flow.Launcher.Memory.FriendAddress = AddressField.Text.Trim();
        _flow.Launcher.Memory.Save();
    }

    private void ShowWay()
    {
        AddressPart.Visibility = Way.IsSteam ? Visibility.Collapsed : Visibility.Visible;
        StartButton.Content = Way.IsSteam ? "Start the game" : "Connect";
        SteamPart.Visibility = Way.IsSteam ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Friends send the address with the port behind it.</summary>
    private void SplitAddress()
    {
        if (FriendAddress.TrySplit(AddressField.Text, out var address, out var port))
        {
            AddressField.Text = address;
            PortField.Text = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _editor.OnEdited();
        }
    }

    private void Start()
    {
        if (Way.IsSteam)
        {
            _flow.Start(StartRequest.JoinBySteam());
            return;
        }

        SplitAddress();
        var isEmpty = AddressField.Text.Trim().Length == 0;
        AddressField.Problem = isEmpty ? "Enter your friend's address." : null;
        if (isEmpty)
        {
            AddressField.FocusBox();
        }
        else if (_editor.Save())
        {
            _flow.Start(StartRequest.JoinByAddress(AddressField.Text.Trim()));
        }
    }
}
