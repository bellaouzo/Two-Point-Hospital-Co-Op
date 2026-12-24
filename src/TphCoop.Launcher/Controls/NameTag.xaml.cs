using System.Windows.Controls;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

/// <summary>A name over a person in the room.</summary>
internal partial class NameTag : UserControl
{
    /// <param name="text">The name.</param>
    /// <param name="isHost">The host has a colour. The place that is still empty is white.</param>
    public NameTag(string text, bool isHost)
    {
        InitializeComponent();
        LabelText.Text = text;
        LabelText.Foreground = (Brush)FindResource(isHost ? "Paper" : "Ink");
        Pill.Background = (Brush)FindResource(isHost ? "HostLip" : "Paper");
    }
}
