using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace TphCoop.Launcher.Controls;

/// <summary>A picture that only decorates. Screen readers skip it, because the text says the same.</summary>
internal sealed class Art : Image
{
    /// <summary>Finds one of the drawings in the Art folder, such as "Icon.play".</summary>
    public static ImageSource Find(string name) => (ImageSource)Application.Current.FindResource(name);

    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
