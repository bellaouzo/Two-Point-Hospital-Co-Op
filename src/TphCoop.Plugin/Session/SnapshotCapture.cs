using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Takes a snapshot by running the game's own save code and keeping the finished files in memory. Nothing is written to
/// disk. It all happens within one frame, so the hospital cannot change in the middle.
/// </summary>
internal static class SnapshotCapture
{
    private static readonly ManualLogSource s_log = PluginLog.For("Snapshot");
    private static bool s_active;
    private static byte[]? s_file;

    /// <summary>Returns the reason why no snapshot can be taken right now, or null when it can.</summary>
    public static string? FindProblem(App app)
    {
        if (app.IsLoading || App.IsQuitting || app.Level == null)
        {
            return "No hospital is open.";
        }

        // The game does not save a bankrupt hospital either.
        return app.Level.FinanceManager.IsBankrupt ? "The hospital is bankrupt." : null;
    }

    /// <summary>
    /// False while the host edits a room or carries something. Loading a snapshot from such a moment works, but the game
    /// cancels the edit and gives some items new IDs, so the two hospitals would not match.
    /// </summary>
    public static bool IsGoodMoment(App app) =>
        FindProblem(app) == null
        && app.Level.BuildingLogic.CurrentState == BuildingLogic.State.Null
        && app.Level.CursorManager.IsModeActive<CursorSelect>();

    /// <exception cref="InvalidOperationException">There is nothing to save now, or the game could not save it.</exception>
    public static Snapshot Take(App app)
    {
        if (FindProblem(app) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var goodMoment = IsGoodMoment(app);
        var time = Stopwatch.StartNew();
        var career = Save(app.SaveSystem, "SaveMetagameImplementationInner", new MetagameSaveData { Metagame = app.Metagame }, app.SaveSystem.CurrentSaveSlot);
        var careerTime = time.ElapsedMilliseconds;
        var level = Save(app.SaveSystem, "SaveLevelImplementationInner", new SaveData { Level = app.Level }, null, app.SaveSystem.CurrentSaveSlot);

        s_log.LogInfo(
            $"Hospital {app.Level.UniqueID}: {level.Length / 1024} KB in {time.ElapsedMilliseconds - careerTime} ms, " +
            $"career: {career.Length / 1024} KB in {careerTime} ms{(goodMoment ? "" : ", in the middle of an edit")}");
        return new Snapshot(app.Level.UniqueID, career, level);
    }

    private static byte[] Save(SaveSystem saves, string method, params object?[] arguments)
    {
        var save = AccessTools.Method(typeof(SaveSystem), method) ?? throw new MissingMethodException(nameof(SaveSystem), method);
        s_file = null;
        s_active = true;
        try
        {
            var succeeded = (bool)save.Invoke(saves, arguments);
            return succeeded && s_file != null
                ? s_file
                : throw new InvalidOperationException($"{method} did not work. The reason is in Player.log.");
        }
        finally
        {
            s_active = false;
            s_file = null;
        }
    }

    /// <summary>Every save file goes through this method, already packed and with its header.</summary>
    [HarmonyPatch(
        typeof(PlatformFileManager),
        nameof(PlatformFileManager.Save),
        typeof(string),
        typeof(Action<BinaryWriter>),
        typeof(bool),
        typeof(Func<MemoryStream, bool>))]
    internal static class KeepInMemoryPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Action<BinaryWriter> writeAction, ref bool __result)
        {
            if (!s_active)
            {
                return true;
            }

            try
            {
                using var stream = new MemoryStream();
                using (var writer = new BinaryWriter(stream, Encoding.Default, leaveOpen: true))
                {
                    writeAction(writer);
                }

                s_file = stream.ToArray();
                __result = true;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(KeepInMemoryPatch), exception);
                __result = false;
            }

            // Never let the original run here. It would replace the player's own save.
            return false;
        }
    }
}
