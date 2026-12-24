using System;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>Asks before co-op is removed. It covers the whole window.</summary>
internal partial class RemoveDialog : UserControl
{
    public RemoveDialog(InstallStatus install)
    {
        InitializeComponent();
        Focusable = false;
        MainText.Text = $"This deletes the {install.List!.FileCount} files the launcher added, the logs they made, and nothing else. "
            + "Your careers stay, including the ones you played together."
            + (install.OtherMods.Count > 0 ? " Your other mods stay too, but they stop working without the mod loader." : "");
        AutomationProperties.SetName(this, "Remove co-op?");
        AutomationProperties.SetHelpText(KeepButton, MainText.Text);
        RemoveButton.Click += (_, _) => Answered?.Invoke(true, SettingsSwitch.IsChecked == true);
        KeepButton.Click += (_, _) => Answered?.Invoke(false, false);

        // The safe answer is the one that Enter gives.
        Loaded += (_, _) => Keyboard.Focus(KeepButton);
    }

    /// <summary>Whether to remove co-op, and whether to delete the settings with it.</summary>
    public event Action<bool, bool>? Answered;
}
