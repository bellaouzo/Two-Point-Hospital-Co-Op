using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using TphCoop.Core;
using TphCoop.Core.Development;
using TphCoop.Plugin.Development;
using UnityEngine;

namespace TphCoop.Plugin;

[BepInPlugin(ModInfo.Id, ModInfo.Name, ModInfo.Version)]
public sealed class CoopPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        LaunchOptions options;
        try
        {
            options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
            if (options.Profile != null)
            {
                var log = Path.Combine(SaveProfile.FolderFor(options.Profile), "coop.log");
                SaveProfile.Prepare(options.Profile, gameObject, Logger);
                BepInEx.Logging.Logger.Listeners.Add(new DiskLogListener(log));
            }
        }
        catch (Exception exception)
        {
            GameProcess.StopNow(Logger, exception.ToString());
            return;
        }

        Logger.LogInfo($"{ModInfo.Name} {ModInfo.Version}, build {BuildId()}");
        Logger.LogInfo($"Unity {Application.unityVersion}, runtime {Environment.Version}");

        MainMenuPatch.Log = Logger;
        new Harmony(ModInfo.Id).PatchAll(typeof(MainMenuPatch));

        if (options.SelfTest)
        {
            RunSelfTest();
        }
    }

    private void RunSelfTest()
    {
        try
        {
            var version = typeof(LiteNetLib.NetManager).Assembly.GetName().Version;
            var works = LoopbackCheck.Run(TimeSpan.FromSeconds(3));
            Logger.LogInfo($"Self-test: LiteNetLib {version} loopback {(works ? "passed" : "FAILED")}");
        }
        catch (Exception exception)
        {
            Logger.LogError($"Self-test: LiteNetLib FAILED: {exception}");
        }
    }

    private static string BuildId() =>
        Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8);
}
