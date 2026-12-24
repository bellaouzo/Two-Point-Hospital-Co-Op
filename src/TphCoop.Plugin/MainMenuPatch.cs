using System;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin;

/// <summary>Reports when the game has finished starting and shows its main menu.</summary>
[HarmonyPatch(typeof(OpeningScreen), nameof(OpeningScreen.Show))]
internal static class MainMenuPatch
{
    public static event Action<App>? Reached;

    [HarmonyPostfix]
    private static void Postfix(App ____app)
    {
        try
        {
            Reached?.Invoke(____app);
        }
        catch (Exception exception)
        {
            PluginLog.Caught(nameof(MainMenuPatch), exception);
        }
    }
}
