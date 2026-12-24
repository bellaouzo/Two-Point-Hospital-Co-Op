using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TphCoop.Core.Launch;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Gets everything ready to host, and starts the game.</summary>
internal partial class HostPage : SheetPage
{
    private readonly SettingsEditor _editor;
    private readonly string? _address = LocalNetwork.FindAddress();

    public HostPage(Flow flow)
    {
        InitializeComponent();
        Scene = "waiting";
        Names = RoomNames.YouHost;
        ShowUsualStatus(flow.Launcher, flow.IsSteamRunning);
        _editor = new SettingsEditor(flow, null, PortField, PasswordField);
        WayPart.Visibility = flow.Launcher.IsSteamCopy ? Visibility.Visible : Visibility.Collapsed;
        Way.IsSteam = flow.Launcher.UsesSteam;
        Way.Changed += (_, _) =>
        {
            flow.Launcher.RememberWay(Way.IsSteam);
            ShowWay();
        };
        AddressNotice.Message = (_address == null
                ? "Your friend enters your IP address."
                : $"On the same network, your friend enters {_address}.") + " Over the internet, your router has to forward the port.";
        CopyButton.Visibility = _address == null ? Visibility.Collapsed : Visibility.Visible;
        CopyButton.Click += (_, _) =>
            CopyButton.Content = _editor.Save() ? Support.CopyText(FriendAddress.Join(_address!, _editor.Settings.Port)) : "Fix the port first";
        BackButton.Click += (_, _) => flow.ShowHome();
        ShowSlots(flow);
        ShowWay();
    }

    public override void Leave() => _editor.Save();

    private void ShowSlots(Flow flow)
    {
        var slots = flow.Launcher.FindCareers();
        var buttons = SlotPart.Children.Cast<RadioButton>().ToArray();
        for (var i = 0; i < buttons.Length; i++)
        {
            buttons[i].Tag = Careers.Describe(slots[i], DateTime.Now);
        }

        // The one from last time, or else the one that was played last.
        var chosen = flow.Launcher.Memory.Slot is { } last && last >= 0 && last < buttons.Length
            ? last
            : Enumerable.Range(0, buttons.Length).OrderByDescending(i => slots[i]).First();
        buttons[chosen].IsChecked = true;
        StartButton.Click += (_, _) =>
        {
            var slot = Array.FindIndex(buttons, button => button.IsChecked == true);
            if (Way.IsSteam || _editor.Save())
            {
                flow.Launcher.RememberSlot(slot);
                flow.Start(StartRequest.Host(Way.IsSteam, slot, isNewCareer: slots[slot] == null));
            }
        };
    }

    private void ShowWay()
    {
        AddressPart.Visibility = Way.IsSteam ? Visibility.Collapsed : Visibility.Visible;
        InviteText.Visibility = Way.IsSteam ? Visibility.Visible : Visibility.Collapsed;
    }
}
