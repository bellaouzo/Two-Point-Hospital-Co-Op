using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using TphCoop.Core;
using TphCoop.Core.Development;
using TphCoop.Plugin.Development;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Menu;
using TphCoop.Plugin.Patching;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin;

[BepInPlugin(ModInfo.Id, ModInfo.Name, ModInfo.Version)]
public sealed class CoopPlugin : BaseUnityPlugin
{
    private static readonly Type[] s_patches = { typeof(MainMenuPatch), typeof(SnapshotCapture.KeepInMemoryPatch), typeof(PauseMenuPatch) };

    private readonly ManualLogSource _log = PluginLog.For("Startup");

    private void Awake()
    {
        LaunchOptions options;
        try
        {
            options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
            if (options.Profile != null)
            {
                PluginLog.Role = options.Profile;
                SaveProfile.Prepare(options.Profile, gameObject);
            }

            PluginLog.WriteTo(Path.Combine(
                options.Profile != null ? SaveProfile.FolderFor(options.Profile) : Paths.BepInExRootPath, "coop.log"));
        }
        catch (Exception exception)
        {
            GameProcess.StopNow(_log, exception.ToString());
            return;
        }

        _log.LogInfo($"{ModInfo.Name} {ModInfo.Version}, build {BuildId()}");
        _log.LogInfo($"Unity {Application.unityVersion}, runtime {Environment.Version}");

        if (FindProblem() is { } problem)
        {
            _log.LogError(problem);
            PlayerNotice.Show(gameObject, $"{problem}\n\nYou can still play on your own as usual.");
            return;
        }

        var runner = SessionRunner.Prepare(gameObject);
        PauseMenuPatch.Runner = runner;
        CoopMenu.Prepare(gameObject, runner);
        MainMenuPatch.Reached += _ => _log.LogInfo("Main menu reached");
        if (options.SelfTest)
        {
            SelfTest.Run();
        }

        if (options.Script.Count > 0)
        {
            DevScriptRunner.Prepare(gameObject, options.Script, SaveProfile.FolderFor(options.Profile!), runner);
        }
    }

    /// <summary>Installs the patches. Returns the reason when co-op cannot run on this copy of the game.</summary>
    private string? FindProblem()
    {
        try
        {
            var problem = GameBuild.FindProblem(
                File.ReadAllText(Path.Combine(Paths.GameRootPath, "version.txt")),
                GameBuild.HashFile(Path.Combine(Paths.ManagedPath, "Assembly-CSharp.dll")));
            if (problem != null)
            {
                return problem;
            }

            var problems = PatchInstaller.Apply(new Harmony(ModInfo.Id), s_patches);
            problems.ToList().ForEach(text => _log.LogError(text));
            return problems.Count == 0 ? null : "Co-op is off. The mod could not attach to the game. Details are in coop.log.";
        }
        catch (Exception exception)
        {
            _log.LogError(exception);
            return "Co-op is off. The mod could not check the game's files. Details are in coop.log.";
        }
    }

    private static string BuildId() =>
        Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
}
