namespace TphCoop.Launcher.Pages;

/// <summary>There is no game yet, so the player has to point at it.</summary>
internal partial class FindGamePage : SheetPage
{
    public FindGamePage(Flow flow)
    {
        InitializeComponent();
        Scene = "plot";
        Reason.Text = flow.Launcher.WasWrongFolder
            ? "There is no TPH.exe in that folder. Choose the folder that has TPH.exe in it."
            : "It isn't in any of your Steam libraries. Choose the folder that has TPH.exe in it.";
        ChooseButton.Click += (_, _) => flow.ChooseFolder();
    }
}
