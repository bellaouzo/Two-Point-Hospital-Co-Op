using System.Collections.Generic;

namespace TphCoop.Launcher.Logic;

/// <summary>What a button on a problem page does.</summary>
internal enum TroubleAction
{
    None,
    CheckAgain,
    ChooseFolder,
    TryInstallAgain,
    Repair,
    OpenLogs,
    StartAgain,
    ChangeAddress,
    GoHome,
    OpenHelp,
}

/// <summary>A problem in plain words, with what the player can do about it.</summary>
internal sealed class Trouble(string title, string text)
{
    public string Title { get; } = title;

    public string Text { get; } = text;

    /// <summary>A line with a red mark, or null.</summary>
    public CheckLine? Check { get; private set; }

    public string? Notice { get; private set; }

    /// <summary>One thing to do, in bold.</summary>
    public string? Advice { get; private set; }

    public IReadOnlyList<string> CheckTogether { get; private set; } = new string[0];

    public (string Label, TroubleAction Action) Primary { get; private set; }

    public (string Label, TroubleAction Action) Secondary { get; private set; }

    public bool HasHelpLink { get; private set; }

    public static Trouble? ForGame(GameFolder game)
    {
        var needs = "Co-op is made for one exact version of the game.";
        var wrong = new CheckLine(CheckStatus.Problem, $"You have {game.Version}, co-op needs {GameFolder.SupportedVersion}", game.FolderPath);
        var verify = "In Steam: right-click Two Point Hospital, then Properties, then Installed Files, then Verify integrity.";
        var trouble = game.Problem switch
        {
            GameProblem.OlderVersion => new Trouble("Your game needs an update", needs)
            {
                Check = wrong, Notice = "Let Steam finish updating the game, then check again.",
            },
            GameProblem.NewerVersion => new Trouble("Your game is too new for this co-op", needs)
            {
                Check = wrong, Notice = "A newer launcher may support this version of the game.",
            },
            GameProblem.UnknownVersion => new Trouble("Which version is your game?", needs)
            {
                Check = new CheckLine(CheckStatus.Problem, "The file version.txt is missing or changed", game.FolderPath), Notice = verify,
            },
            GameProblem.ChangedFiles => new Trouble("Your game has changed files", "The version is right, but the game's code is not the original.")
            {
                Check = new CheckLine(CheckStatus.Problem, "Assembly-CSharp.dll is different", game.FolderPath), Notice = verify,
            },
            GameProblem.Unreadable => new Trouble("Can't check your game", "Some of the game's files are missing, or Windows won't let the launcher read them.")
            {
                Check = new CheckLine(CheckStatus.Problem, "The game's files can't be read", game.FolderPath), Notice = verify,
            },
            _ => null,
        };
        return trouble?.With(("Check again", TroubleAction.CheckAgain), ("Choose another folder", TroubleAction.ChooseFolder));
    }

    public static Trouble ForOtherLoader(GameFolder game) =>
        new Trouble("There is a mod loader already", "Co-op brings its own mod loader and can't share one. Nothing was changed.")
        {
            Check = new CheckLine(CheckStatus.Problem, "Another mod loader is installed", game.FolderPath),
            Notice = "Remove BepInEx and its mods from this folder first, or use a separate copy of the game for co-op.",
        }.With(("Check again", TroubleAction.CheckAgain), ("Choose another folder", TroubleAction.ChooseFolder));

    /// <param name="exception">What went wrong.</param>
    /// <param name="isRemoving">True when co-op was being removed.</param>
    public static Trouble ForInstall(InstallException exception, bool isRemoving = false)
    {
        var unchanged = exception.IsRestored ? " Nothing was changed." : " Some files could not be put back.";
        var work = isRemoving ? "remove" : "add";
        var trouble = exception.Problem switch
        {
            InstallProblem.GameRunning => new Trouble("The game is still open", $"Windows won't let the launcher {work} files while the game is running.{unchanged}")
            {
                Advice = "Quit Two Point Hospital, then try again.",
            },
            InstallProblem.OtherLoader => new Trouble("There is a mod loader already", $"Co-op brings its own mod loader and can't share one.{unchanged}")
            {
                Advice = "Remove BepInEx and its mods from this folder first.",
            },
            InstallProblem.FileInTheWay => new Trouble("A file is in the way", $"This file did not come from the launcher, so it was left alone: {exception.Detail}.{unchanged}")
            {
                Advice = "Move the file somewhere else, then try again.",
            },
            InstallProblem.LauncherTooOld => new Trouble("This launcher is too old", $"Co-op {exception.Detail} was installed by a newer launcher.{unchanged}")
            {
                Advice = "Use the newer launcher.",
            },
            InstallProblem.NoAccess => new Trouble("Windows said no", $"The launcher is not allowed to change files in the game folder.{unchanged}")
            {
                Advice = "Close the launcher, right-click it and choose Run as administrator.",
            },
            InstallProblem.FileTakenAway => new Trouble("A file disappeared", $"Another program removed {exception.Detail} right after it was added.{unchanged}")
            {
                Advice = "Look at the messages from your antivirus program, then try again.",
            },
            _ => new Trouble(isRemoving ? "Co-op was not removed" : "Co-op was not installed", $"Windows reported: {exception.Detail}{unchanged}")
            {
                Advice = "Check that the disk has free space, then try again.",
            },
        };
        return trouble.With(
            isRemoving ? ("Back", TroubleAction.GoHome) : ("Try again", TroubleAction.TryInstallAgain), ("Open the logs", TroubleAction.OpenLogs));
    }

    public static Trouble ForDamage(InstallStatus install) =>
        new Trouble("Co-op needs a repair", HealthCheck.DescribeDamage(install) + " An antivirus program or another mod may have done that.")
            .With(("Repair", TroubleAction.Repair), ("Open the logs", TroubleAction.OpenLogs));

    public static Trouble ForStart(bool isThroughSteam) =>
        new Trouble("The game didn't open", isThroughSteam ? "Steam was asked to start it, but nothing happened." : "Windows was asked to start it, but nothing happened.")
        {
            Advice = isThroughSteam ? "Look at the Steam window. It may be waiting for an answer." : "Try to start TPH.exe in the game folder yourself.",
            HasHelpLink = true,
        }.With(("Try again", TroubleAction.StartAgain), ("Back", TroubleAction.GoHome));

    /// <summary>For when the game was closed after joining did not work.</summary>
    /// <summary>The player's choice could not be left for the mod.</summary>
    public static Trouble ForRequest(string reason) =>
        new Trouble("The game was not started", $"The launcher could not write to the game folder. Windows reported: {reason}")
            .With(("Try again", TroubleAction.StartAgain), ("Back", TroubleAction.GoHome));

    public static Trouble ForJoin(CoopLog log, bool isBySteam, string address, int port)
    {
        var trouble = log.HadNoAnswer && isBySteam
            ? new Trouble("Couldn't reach your friend", "Steam didn't get an answer from your friend's game.")
            {
                CheckTogether = new[] { "Your friend's game is still open, and they are hosting.", "You are both signed in to Steam." },
            }
            : log.HadNoAnswer
            ? new Trouble("Couldn't reach your friend", address.Length > 0 ? $"Nothing answered at {address}, port {port}." : "Nothing answered.")
            {
                CheckTogether = new[]
                {
                    "Your friend is hosting and chose IP address.", "The address and port are the same on both screens.",
                    "Over the internet, your friend's router forwards the port.",
                },
            }
            : new Trouble("Couldn't join your friend", log.JoinProblem ?? "");
        trouble.HasHelpLink = true;
        return trouble.With(
            ("Try again", TroubleAction.StartAgain), isBySteam ? ("Back", TroubleAction.GoHome) : ("Change address", TroubleAction.ChangeAddress));
    }

    private Trouble With((string, TroubleAction) primary, (string, TroubleAction) secondary)
    {
        Primary = primary;
        Secondary = secondary;
        return this;
    }
}
