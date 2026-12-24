using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TphCoop.Core.Development;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Mirror;
using TphCoop.Plugin.Patching;

namespace TphCoop.Plugin.Development;

/// <summary>Checks inside the real game that the things every feature relies on work.</summary>
internal static class SelfTest
{
    private static int s_calls;

    public static void Run()
    {
        var log = PluginLog.For("SelfTest");
        Check("network library", () => LoopbackCheck.Run(TimeSpan.FromSeconds(3)));
        Check("missing patch target is refused", () => Problems(typeof(MissingTarget)) == 1);
        Check("unguarded patch is refused", () => Problems(typeof(Unguarded)) == 1);
        Check("error inside a patch stays there", FaultStaysInside);
        Check("every part of an entity is sorted for a guest", () => MirrorComponents.FindUnsorted().Count == 0);

        void Check(string name, Func<bool> test)
        {
            try
            {
                var passed = test();
                log.Log(
                    passed ? BepInEx.Logging.LogLevel.Info : BepInEx.Logging.LogLevel.Error,
                    $"{name}: {(passed ? "passed" : "FAILED")}");
            }
            catch (Exception exception)
            {
                log.LogError($"{name}: FAILED: {exception}");
            }
        }
    }

    private static int Problems(Type patch) => PatchInstaller.Apply(new Harmony("tphcoop.selftest"), patch).Count;

    /// <summary>The log should show the test error exactly once, although it happens 50 times.</summary>
    private static bool FaultStaysInside()
    {
        var harmony = new Harmony("tphcoop.selftest");
        var problems = PatchInstaller.Apply(harmony, typeof(Faulty));
        for (var i = 0; i < 50; i++)
        {
            Target();
        }

        harmony.UnpatchSelf();
        return problems.Count == 0 && s_calls == 50;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Target() => s_calls++;

    [HarmonyPatch(typeof(SelfTest), nameof(Target))]
    private static class Faulty
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                throw new InvalidOperationException("This is a test error. It should appear once.");
            }
            catch (Exception exception)
            {
                PluginLog.Caught("SelfTest patch", exception);
            }
        }
    }

    [HarmonyPatch(typeof(SelfTest), "NoSuchMethod")]
    private static class MissingTarget
    {
    }

    [HarmonyPatch(typeof(SelfTest), nameof(Target))]
    private static class Unguarded
    {
        [HarmonyPrefix]
        private static void Prefix() => s_calls--;
    }
}
