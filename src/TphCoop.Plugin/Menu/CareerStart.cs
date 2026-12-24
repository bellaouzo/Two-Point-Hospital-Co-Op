using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using TH20;

namespace TphCoop.Plugin.Menu;

/// <summary>Opens a career the way the main menu's own buttons do.</summary>
internal static class CareerStart
{
    private static readonly FieldInfo s_running = AccessTools.Field(typeof(OpeningScreen), "_currentOperationCoroutine")
        ?? throw new MissingFieldException(nameof(OpeningScreen), "_currentOperationCoroutine");

    private static readonly MethodInfo s_start = AccessTools.Method(typeof(OpeningScreen), "StartGame")
        ?? throw new MissingMethodException(nameof(OpeningScreen), "StartGame");

    /// <summary>True while the main menu already opens a career. The game's own buttons do nothing then.</summary>
    public static bool IsBusy(App app) => s_running.GetValue(app.OpeningScreen) != null;

    /// <param name="app">The game, with the main menu open.</param>
    /// <param name="slot">Counts from 0.</param>
    /// <param name="isNew">Replaces what is in the slot.</param>
    public static void Open(App app, int slot, bool isNew)
    {
        var routine = (IEnumerator)s_start.Invoke(app.OpeningScreen, new object[] { isNew, slot, false });
        s_running.SetValue(app.OpeningScreen, app.OpeningScreen.StartCoroutine(routine));
    }
}
