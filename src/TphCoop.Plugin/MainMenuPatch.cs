using BepInEx.Logging;
using HarmonyLib;
using TH20;

namespace TphCoop.Plugin;

/// <summary>Shows in the log that patching works and that the game got as far as its main menu.</summary>
[HarmonyPatch(typeof(OpeningScreen), nameof(OpeningScreen.Show))]
internal static class MainMenuPatch
{
    internal static ManualLogSource? Log;

    [HarmonyPostfix]
    private static void Postfix() => Log?.LogInfo("Main menu reached");
}
