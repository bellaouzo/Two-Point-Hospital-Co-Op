using System;
using System.Windows;
using System.Windows.Controls;

namespace TphCoop.Launcher.Controls;

/// <summary>The choice between a Steam invite and an IP address.</summary>
internal partial class ConnectBy : UserControl
{
    public ConnectBy() => InitializeComponent();

    public event EventHandler? Changed;

    public bool IsSteam
    {
        get => SteamPart.IsChecked == true;
        set => (value ? SteamPart : AddressPart).IsChecked = true;
    }

    private void OnChecked(object sender, RoutedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
