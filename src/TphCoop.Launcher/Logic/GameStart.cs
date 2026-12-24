using System.Diagnostics;
using System.IO;

namespace TphCoop.Launcher.Logic;

/// <summary>The command that starts the game.</summary>
internal sealed class GameStart
{
    /// <summary>Switches the mod loader on for one start. It is installed switched off.</summary>
    private const string CoopSwitch = "--doorstop-enabled true";

    private GameStart(string program, string arguments, string folder, bool isThroughSteam)
    {
        Program = program;
        Arguments = arguments;
        WorkingFolder = folder;
        IsThroughSteam = isThroughSteam;
    }

    public string Program { get; }

    public string Arguments { get; }

    public string WorkingFolder { get; }

    public bool IsThroughSteam { get; }

    public static GameStart Plan(string gameFolder, bool withCoop, Steam steam)
    {
        var coop = withCoop ? CoopSwitch : "";

        // Started any other way, a Steam copy asks Steam to start it again and quits. The switch would be lost.
        return steam.Program is { } program && steam.Manages(gameFolder)
            ? new GameStart(program, $"-applaunch {Steam.GameId} {coop}".TrimEnd(), Path.GetDirectoryName(program)!, true)
            : new GameStart(Path.Combine(gameFolder, GameFolder.ProgramName), coop, gameFolder, false);
    }

    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not start it.</exception>
    public void Run()
    {
        var start = new ProcessStartInfo(Program, Arguments) { WorkingDirectory = WorkingFolder, UseShellExecute = false };
        using var process = Process.Start(start);
    }
}
