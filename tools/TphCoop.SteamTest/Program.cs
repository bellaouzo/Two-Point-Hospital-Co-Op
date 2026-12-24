using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Steamworks;

namespace TphCoop.SteamTest;

internal static class Program
{
    /// <summary>Spacewar, Valve's example app. Every Steam account may use it. Only this tool does, never the mod or the launcher.</summary>
    private const uint ExampleApp = 480;

    private static int Main(string[] arguments)
    {
        if (arguments.Contains("--dry-run"))
        {
            return DryRun.Run();
        }

        var folder = AppDomain.CurrentDomain.BaseDirectory;
        if (File.Exists(Path.Combine(folder, "TPH.exe")))
        {
            return Fail("This tool must not lie in a game folder. Move it to a folder of its own.");
        }

        // Steam looks for steam_appid.txt here.
        Environment.CurrentDirectory = folder;
        Console.Title = "Steam connection test";
        Report.Say("This tests the connection of the co-op mod through Steam, without the game.");
        Report.Say("While it runs, Steam shows your friends that you play Spacewar, Valve's example app.\n");
        try
        {
            return Start(Path.Combine(folder, "steam-test-report.txt"));
        }
        catch (DllNotFoundException)
        {
            return Fail("steam_api64.dll is missing. Copy the whole folder and not only the program.");
        }
    }

    private static int Start(string reportPath)
    {
        if (!SteamAPI.IsSteamRunning())
        {
            return Fail("Steam is not running. Start it, sign in and try again.");
        }

        var answer = SteamAPI.InitEx(out var details);
        if (answer != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
        {
            return Fail($"Steam did not let the test in: {details}");
        }

        try
        {
            if (SteamUtils.GetAppID().m_AppId != ExampleApp)
            {
                return Fail("Steam started this as another app. Start the program by itself and not from Steam.");
            }

            var clock = Stopwatch.StartNew();
            var report = new Report(reportPath);
            using var test = new SteamTest(report, () => clock.Elapsed.TotalSeconds);
            while (test.Update())
            {
                SteamAPI.RunCallbacks();
                Thread.Sleep(10);
            }

            test.Finish();

            // The goodbye needs a moment to get out.
            for (var end = clock.Elapsed.TotalSeconds + 3; clock.Elapsed.TotalSeconds < end;)
            {
                SteamAPI.RunCallbacks();
                Thread.Sleep(10);
            }

            Wait();
            return report.Failures;
        }
        finally
        {
            SteamAPI.Shutdown();
        }
    }

    private static int Fail(string reason)
    {
        Report.Say(reason);
        Wait();
        return 1;
    }

    /// <summary>Started with a double click, the window would close before anyone can read it.</summary>
    private static void Wait()
    {
        if (!Console.IsInputRedirected)
        {
            Report.Say("\nPress any key to close.");
            Console.ReadKey(true);
        }
    }
}
