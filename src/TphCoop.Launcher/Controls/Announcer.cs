using System.Windows;
using System.Windows.Automation.Peers;

namespace TphCoop.Launcher.Controls;

internal static class Announcer
{
    /// <summary>Lets a screen reader read a text that changed. The text needs a LiveSetting.</summary>
    public static void Announce(UIElement text)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(text)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
