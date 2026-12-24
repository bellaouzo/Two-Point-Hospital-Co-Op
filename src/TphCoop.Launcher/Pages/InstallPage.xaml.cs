using TphCoop.Launcher.Logic;

namespace TphCoop.Launcher.Pages;

/// <summary>The game was found and co-op can be installed.</summary>
internal partial class InstallPage : SheetPage
{
    public InstallPage(Flow flow)
    {
        InitializeComponent();
        Scene = "blueprint";
        var game = flow.Launcher.Game!;
        Fill(Checks, new[]
        {
            new CheckLine(CheckStatus.Good, "Found your game", game.FolderPath),
            new CheckLine(CheckStatus.Good, "Right version", $"Two Point Hospital {game.Version}"),
        });
        Promise.Message = "Your careers stay as they are. Starting the game "
            + (flow.Launcher.IsSteamCopy ? "from Steam" : "any other way") + " still gives you the normal game.";
        InstallButton.Click += (_, _) => flow.Install("Building your co-op wing");
        OtherFolderButton.Click += (_, _) => flow.ChooseFolder();
    }
}
