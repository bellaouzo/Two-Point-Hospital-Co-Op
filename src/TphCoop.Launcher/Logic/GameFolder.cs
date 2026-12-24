using System;
using System.IO;
using System.Linq;
using TphCoop.Core;

namespace TphCoop.Launcher.Logic;

internal enum GameProblem
{
    None,

    /// <summary>There is no TPH.exe in the folder.</summary>
    NoGame,
    OlderVersion,
    NewerVersion,

    /// <summary>version.txt is missing or says something unexpected.</summary>
    UnknownVersion,

    /// <summary>The version is right, but the code is not the original.</summary>
    ChangedFiles,

    /// <summary>Files are missing, or Windows does not let the launcher read them.</summary>
    Unreadable,
}

/// <summary>One copy of the game, and whether co-op can run on it.</summary>
internal sealed class GameFolder
{
    public const string ProgramName = "TPH.exe";

    private GameFolder(string path, string version, GameProblem problem)
    {
        FolderPath = path;
        Version = version;
        Problem = problem;
    }

    public string FolderPath { get; }

    /// <summary>The short version, like 1.29.52, or an empty text.</summary>
    public string Version { get; }

    public GameProblem Problem { get; }

    public static string SupportedVersion => Shorten(GameBuild.SupportedVersion);

    public static GameFolder Check(string folder)
    {
        if (!File.Exists(Path.Combine(folder, ProgramName)))
        {
            return new GameFolder(folder, "", GameProblem.NoGame);
        }

        var version = "";
        try
        {
            var versionFile = Path.Combine(folder, "version.txt");
            version = File.Exists(versionFile) ? File.ReadAllText(versionFile).Trim() : "";
            if (GameBuild.FindProblem(version, GameBuild.SupportedCodeHash) != null)
            {
                return new GameFolder(folder, Shorten(version), CompareVersion(version));
            }

            var hash = GameBuild.HashFile(Path.Combine(folder, "TPH_Data", "Managed", "Assembly-CSharp.dll"));
            var problem = GameBuild.FindProblem(version, hash) == null ? GameProblem.None : GameProblem.ChangedFiles;
            return new GameFolder(folder, Shorten(version), problem);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new GameFolder(folder, Shorten(version), GameProblem.Unreadable);
        }
    }

    /// <summary>The same folder, after it turned out that Windows does not let the launcher look into it.</summary>
    public static GameFolder Unreadable(GameFolder game) => new(game.FolderPath, game.Version, GameProblem.Unreadable);

    private static GameProblem CompareVersion(string version)
    {
        if (!System.Version.TryParse(Shorten(version), out var found))
        {
            return GameProblem.UnknownVersion;
        }

        var supported = System.Version.Parse(SupportedVersion);
        var order = found.CompareTo(supported);

        // The same number from another day. The part after the plus is the build date.
        order = order != 0 ? order : string.CompareOrdinal(version, GameBuild.SupportedVersion);
        return order < 0 ? GameProblem.OlderVersion : GameProblem.NewerVersion;
    }

    private static string Shorten(string version)
    {
        var text = version.Split('+')[0].Trim();
        return text.Length <= 32 && text.All(letter => letter is >= ' ' and <= '~') ? text : "";
    }
}
