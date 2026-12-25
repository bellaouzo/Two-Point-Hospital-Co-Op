using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using TphCoop.Core;
using TphCoop.Core.Development;
using TphCoop.Core.Launch;
using TphCoop.Plugin.Development;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Menu;
using TphCoop.Plugin.Mirror;
using TphCoop.Plugin.Patching;
using TphCoop.Plugin.Session;
using TphCoop.Plugin.Steam;
using UnityEngine;

namespace TphCoop.Plugin;

[BepInPlugin(ModInfo.Id, ModInfo.Name, ModInfo.Version)]
public sealed class CoopPlugin : BaseUnityPlugin
{
    private static readonly Type[] s_patches =
        new[] { typeof(MainMenuPatch), typeof(SnapshotCapture.KeepInMemoryPatch), typeof(PauseMenuPatch), typeof(TimeFreeze.Patch), typeof(SkipIntroPatch) }
            .Concat(VisitGuardPatches.All).ToArray();

    /// <summary>For classes that must not be touched before the game has started.</summary>
    private static readonly Type[] s_menuPatches =
        ContentFilterPatches.All.Concat(Entities.Patches).Append(typeof(VisitGuardPatches.SlotFolderPatch)).ToArray();

    private readonly ManualLogSource _log = PluginLog.For("Startup");
    private readonly Harmony _harmony = new(ModInfo.Id);
    private bool _reachedMenu;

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

        ModSettings.Read(Config);
        PluginLog.IsVerbose = ModSettings.IsVerbose;
        if (PluginLog.IsVerbose)
        {
            _log.LogInfo("Verbose logging is on");
            DescribePc();
        }

        if (FindProblem() is { } problem)
        {
            _log.LogError(problem);
            PlayerNotice.Show(gameObject, $"{problem}\n\nYou can still play on your own as usual.");
            return;
        }

        VisitGuard.DeleteOldFolders();
        MainMenuPatch.Reached += _ => InstallMenuPatches();
        var runner = SessionRunner.Prepare(gameObject);
        PauseMenuPatch.Runner = runner;
        var invites = InviteFlow.Prepare(gameObject, runner);
        var steam = SteamLobby.Prepare(gameObject, runner, invites);
        PauseMenuPatch.Steam = steam;
        Notice.Prepare(gameObject);
        CoopMenu.Prepare(gameObject, runner, steam, TakeRequest(options.Profile));
        MainMenuPatch.Reached += _ => _log.LogInfo("Main menu reached");
        if (options.SelfTest)
        {
            SelfTest.Run();
        }

        if (options.Script.Count > 0)
        {
            DevScriptRunner.Prepare(gameObject, options.Script, SaveProfile.FolderFor(options.Profile!), runner, invites);
        }
    }

    private void InstallMenuPatches()
    {
        if (_reachedMenu)
        {
            return;
        }

        _reachedMenu = true;
        _log.LogInfo($"The start took {Time.realtimeSinceStartup:0.0} seconds");

        // Without these, a visit is refused before it starts. VisitGuard checks that.
        PatchInstaller.Apply(_harmony, s_menuPatches).ToList().ForEach(text => _log.LogError(text));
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

            var problems = PatchInstaller.CheckOnly(s_menuPatches.Concat(MirrorPatches.All).ToArray());
            problems = problems.Count > 0 ? problems : PatchInstaller.Apply(_harmony, s_patches);
            problems.ToList().ForEach(text => _log.LogError(text));
            return problems.Count == 0 ? null : "Co-op is off. The mod could not attach to the game. Details are in coop.log.";
        }
        catch (Exception exception)
        {
            _log.LogError(exception);
            return "Co-op is off. The mod could not check the game's files. Details are in coop.log.";
        }
    }

    /// <summary>What the player chose in the launcher, or null. A test copy has its own, because two copies share the game folder.</summary>
    private StartRequest? TakeRequest(string? profile)
    {
        try
        {
            var path = profile == null
                ? Path.Combine(Paths.GameRootPath, StartRequest.RelativePath)
                : Path.Combine(SaveProfile.FolderFor(profile), Path.GetFileName(StartRequest.RelativePath));
            var request = StartRequest.Take(path, DateTime.UtcNow);
            if (request != null)
            {
                _log.LogInfo($"From the launcher: {request.Mode}, {(request.IsBySteam ? "Steam" : "IP address")}");
            }

            return request;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log.LogWarning($"The choice from the launcher could not be read: {exception.Message}");
            return null;
        }
    }

    /// <summary>For the detailed log. Nothing that says who the player is.</summary>
    private void DescribePc()
    {
        _log.LogDebug($"{SystemInfo.operatingSystem}, {SystemInfo.processorType}, {SystemInfo.systemMemorySize} MB of memory");
        _log.LogDebug($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height}, full screen {(Screen.fullScreen ? "on" : "off")}");
        _log.LogDebug($"Settings: skip intro {ModSettings.SkipIntro}, port {ModSettings.Port}, "
            + $"name {(ModSettings.Name.Length > 0 ? "set" : "empty")}, password {(ModSettings.Password.Length > 0 ? "set" : "empty")}");
        _log.LogDebug($"Mods: {string.Join(", ", BepInEx.Bootstrap.Chainloader.PluginInfos.Values.Select(plugin => $"{plugin.Metadata.Name} {plugin.Metadata.Version}"))}");
    }

    private static string BuildId() =>
        Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
}
