using System.Windows.Automation;
using TphCoop.Launcher.Controls;

namespace TphCoop.Launcher.Pages;

/// <summary>Something takes a moment: installing, removing, or starting the game.</summary>
internal partial class WorkingPage : SheetPage
{
    public WorkingPage(string title, string text, string scene, RoomNames names = RoomNames.None, string? status = null)
    {
        InitializeComponent();
        Scene = scene;
        Names = names;
        Status = status;
        TitleText.Text = title;
        MainText.Text = text;
        AutomationProperties.SetName(Bar, title);
    }

    /// <param name="share">From 0 to 1.</param>
    /// <param name="caption">What is happening right now.</param>
    public void Show(double share, string caption)
    {
        Bar.Value = share;
        if (Caption.Text != caption)
        {
            Caption.Text = caption;
            Announcer.Announce(Caption);
        }
    }
}
