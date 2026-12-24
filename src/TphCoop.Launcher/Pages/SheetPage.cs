using System.Collections.Generic;
using System.Windows.Controls;
using TphCoop.Launcher.Controls;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Who stands in the room, with their names.</summary>
internal enum RoomNames
{
    None,
    YouHost,
    FriendHosts,
}

/// <summary>What the white sheet shows, together with the room next to it.</summary>
internal abstract class SheetPage : UserControl
{
    protected SheetPage() => Focusable = false;

    /// <summary>plot, blueprint, building, waiting, together or closed.</summary>
    public string Scene { get; protected set; } = "together";

    public RoomNames Names { get; protected set; }

    /// <summary>Uses the width and height of the window, for pages with a lot to read.</summary>
    public bool IsWide { get; protected set; }

    /// <summary>The words in the corner of the room, or null.</summary>
    public string? Status { get; protected set; }

    /// <summary>Yellow instead of green.</summary>
    public bool NeedsAttention { get; protected set; }

    /// <summary>Where typing goes when the page opens. Usually that is the first button.</summary>
    public virtual Field? FirstField => null;

    /// <summary>Called when another page takes over or the window closes.</summary>
    public virtual void Leave()
    {
    }

    /// <summary>The usual words in the corner while nothing special goes on.</summary>
    protected void ShowUsualStatus(LauncherModel launcher, bool isSteamRunning)
    {
        var version = launcher.Install?.Version;
        (Status, NeedsAttention) = launcher.Install?.State switch
        {
            InstallState.Ready when launcher.IsSteamCopy && !isSteamRunning => ("Steam isn't running", true),
            InstallState.Ready => ($"Co-op {version} is ready", false),
            InstallState.Damaged => ($"Co-op {version} needs a repair", true),
            InstallState.UpdateAvailable when launcher.ShowsUpdate => ($"Co-op {version}, update available", true),
            InstallState.UpdateAvailable or InstallState.NewerInstalled => ($"Co-op {version}", false),
            _ => ((string?)null, false),
        };
    }

    protected static void Fill(Panel panel, IEnumerable<CheckLine> lines)
    {
        panel.Children.Clear();
        foreach (var line in lines)
        {
            panel.Children.Add(new CheckRow(line));
        }
    }
}
