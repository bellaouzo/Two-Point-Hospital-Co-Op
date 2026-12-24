using System.Collections.Generic;
using System.Linq;

namespace TphCoop.Launcher.Logic;

internal enum CheckStatus
{
    Good,
    Attention,
    Problem,
}

/// <summary>One line on the Help page.</summary>
internal sealed class CheckLine(CheckStatus status, string title, string detail)
{
    public CheckStatus Status { get; } = status;

    public string Title { get; } = title;

    public string Detail { get; } = detail;
}

/// <summary>Looks for anything that would keep co-op from working.</summary>
internal static class HealthCheck
{
    private static readonly string[] s_numbers = { "No", "One", "Two", "Three", "Four", "Five" };

    /// <summary>The lines to show. What needs attention comes first.</summary>
    public static IReadOnlyList<CheckLine> Run(LauncherModel launcher, bool isSteamRunning)
    {
        var lines = new List<CheckLine> { CheckGame(launcher.Game) };
        if (launcher.Game != null)
        {
            lines.Add(CheckInstall(launcher));
        }

        if (launcher.Install is { OtherMods.Count: > 0 } install)
        {
            var isOne = install.OtherMods.Count == 1;
            lines.Add(new CheckLine(
                CheckStatus.Attention, isOne ? "Another mod is installed too" : $"{install.OtherMods.Count} other mods are installed too",
                "Co-op is only tested on its own. If something goes wrong, try it without other mods."));
        }

        // Without a Steam copy, Steam does not matter.
        if (launcher.IsSteamCopy)
        {
            lines.Add(isSteamRunning
                ? new CheckLine(CheckStatus.Good, "Steam is running", "You can invite friends and accept invites.")
                : new CheckLine(CheckStatus.Attention, "Steam isn't running", "It opens with the game. To see an invite before that, start Steam."));
        }

        return lines.OrderBy(line => line.Status == CheckStatus.Good).ToList();
    }

    public static string Title(IReadOnlyList<CheckLine> lines)
    {
        var count = lines.Count(line => line.Status != CheckStatus.Good);
        return count == 0 ? "Everything looks fine" : $"{s_numbers[count]} {(count == 1 ? "thing" : "things")} to fix";
    }

    private static CheckLine CheckGame(GameFolder? game)
    {
        if (game == null)
        {
            return new CheckLine(CheckStatus.Problem, "Game not found", "Open Install and choose the folder that has TPH.exe in it.");
        }

        var title = game.Problem switch
        {
            GameProblem.None => $"Game found, version {game.Version}",
            GameProblem.ChangedFiles => "The game's files are different",
            GameProblem.OlderVersion or GameProblem.NewerVersion => $"You have {game.Version}, co-op needs {GameFolder.SupportedVersion}",
            _ => "The game's version can't be read",
        };
        return new CheckLine(game.Problem == GameProblem.None ? CheckStatus.Good : CheckStatus.Problem, title, game.FolderPath);
    }

    private static CheckLine CheckInstall(LauncherModel launcher)
    {
        var install = launcher.Install;
        var version = install?.Version;
        return install?.State switch
        {
            InstallState.Ready => new CheckLine(CheckStatus.Good, $"Co-op {version} is complete", $"All {install.List!.FileCount} files are in place."),
            InstallState.Damaged => new CheckLine(CheckStatus.Problem, $"Co-op {version} needs a repair", DescribeDamage(install) + " Choose Repair in Settings."),
            InstallState.UpdateAvailable => new CheckLine(
                CheckStatus.Attention, $"There is an update to {launcher.Bundle.Version}", $"You have {version}. You and your friend need the same version."),
            InstallState.NewerInstalled => new CheckLine(
                CheckStatus.Attention, "This launcher is too old", $"Co-op {version} was installed by a newer one. Use that launcher instead."),
            InstallState.OtherLoader => new CheckLine(
                CheckStatus.Problem, "Another mod loader is installed", "Co-op brings its own and can't share one."),
            _ => new CheckLine(CheckStatus.Attention, "Co-op isn't installed yet", "Open Install to add it."),
        };
    }

    public static string DescribeDamage(InstallStatus install)
    {
        var count = install.Damaged.Count;
        return count == 0 ? "The last installation did not finish."
            : count == 1 ? "1 file is missing or changed."
            : $"{count} files are missing or changed.";
    }
}
