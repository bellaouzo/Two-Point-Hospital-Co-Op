using System;
using System.Windows.Controls;

namespace TphCoop.Launcher.Pages;

/// <summary>The settings for the game and the launcher. Every change is saved at once.</summary>
internal partial class SettingsPage : SheetPage
{
    private readonly SettingsEditor _editor;

    public SettingsPage(Flow flow)
    {
        InitializeComponent();
        Status = "Changes are saved as you make them";
        FolderText.Text = flow.Launcher.Game!.FolderPath;
        NameField.Hint = flow.Launcher.IsSteamCopy ? "Your Steam name" : "Player";
        _editor = new SettingsEditor(flow, NameField, PortField, PasswordField);
        _editor.Failed += reason => flow.ShowStatus($"Not saved. {reason}", needsAttention: true);
        SkipIntroSwitch.IsChecked = _editor.Settings.SkipIntro;
        OnSwitched(SkipIntroSwitch, isOn =>
        {
            _editor.Settings.SkipIntro = isOn;
            _editor.OnEdited();
        });

        var memory = flow.Launcher.Memory;
        UpdateSwitch.IsChecked = !memory.IsUpdateCheckOff;
        OnSwitched(UpdateSwitch, isOn =>
        {
            memory.IsUpdateCheckOff = !isOn;
            memory.Save();
        });
        OpenButton.Click += (_, _) => Support.OpenFolder(flow.Launcher.Game.FolderPath);
        ChangeButton.Click += (_, _) => flow.ChooseFolder();
        RepairButton.Click += (_, _) => flow.Install("Repairing co-op");
        RemoveButton.Click += (_, _) => flow.AskToRemove();
    }

    public override void Leave() => _editor.Save();

    // Not Click: a screen reader switches without clicking.
    private static void OnSwitched(CheckBox box, Action<bool> change)
    {
        box.Checked += (_, _) => change(true);
        box.Unchecked += (_, _) => change(false);
    }
}
