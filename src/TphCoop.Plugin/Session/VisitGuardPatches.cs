using System;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Everything that could change a guest's own game, asked through <see cref="VisitGuard"/>. The file methods are the lowest
/// ones in the game, so nothing gets around them. When a check fails, the answer is always no.
/// </summary>
internal static class VisitGuardPatches
{
    public static readonly Type[] All =
    {
        typeof(SavePatch),
        typeof(DeletePatch),
        typeof(MovePatch),
        typeof(DeleteFolderPatch),
        typeof(RestoreBackupPatch),
        typeof(RenumberBackupsPatch),
        typeof(StatPatch),
        typeof(AchievementPatch),
        typeof(NoSavingPatch),
        typeof(NoUploadPatch),
    };

    /// <summary>Reports success, because the game shows an error otherwise.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.Save))]
    internal static class SavePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string filePath, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(filePath))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(SavePatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>Deleting a save, with or without its backups.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.DeleteSave))]
    internal static class DeletePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string path, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(path))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(DeletePatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>Moving a file, which also replaces one.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.MoveSave))]
    internal static class MovePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string sourcePath, string destinationPath, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(sourcePath) && VisitGuard.Allows(destinationPath))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(MovePatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>Deleting a sandbox game.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.DeleteDirectory))]
    internal static class DeleteFolderPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string path, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(path))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(DeleteFolderPatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>Replacing a save with its backup.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.MoveAllBackupSavesUp))]
    internal static class RestoreBackupPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string path, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(path))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(RestoreBackupPatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>Renaming backups to close a gap.</summary>
    [HarmonyPatch(typeof(StandaloneSave), nameof(StandaloneSave.FixupBackupSaveIndices))]
    internal static class RenumberBackupsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(string path, ref bool __result)
        {
            try
            {
                if (VisitGuard.Allows(path))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(RenumberBackupsPatch), exception);
            }

            __result = true;
            return false;
        }
    }

    /// <summary>The friend's career numbers must not end up in this player's Steam statistics.</summary>
    [HarmonyPatch(typeof(PlatformStatsAndAchievements), nameof(PlatformStatsAndAchievements.SetStatValue))]
    internal static class StatPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(StatPatch), exception);
            }

            return false;
        }
    }

    /// <summary>
    /// The game hands out achievements for a career when its map opens. Card M8.8 decides what a guest can earn.
    /// </summary>
    [HarmonyPatch(typeof(PlatformStatsAndAchievements), nameof(PlatformStatsAndAchievements.TriggerAchievement))]
    internal static class AchievementPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AchievementPatch), exception);
            }

            return false;
        }
    }

    /// <summary>Quick save, quick load and their keys all ask this first.</summary>
    [HarmonyPatch(typeof(GameMode), nameof(GameMode.AllowGameToBeSaved))]
    internal static class NoSavingPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref bool __result)
        {
            try
            {
                __result &= !VisitGuard.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(NoSavingPatch), exception);
            }
        }
    }

    /// <summary>The game uploads a summary of the career for friends to see. A friend's career is not this player's.</summary>
    [HarmonyPatch(typeof(GameModeCareer), nameof(GameModeCareer.OnlineFeaturesEnabled))]
    internal static class NoUploadPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref bool __result)
        {
            try
            {
                __result &= !VisitGuard.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(NoUploadPatch), exception);
            }
        }
    }

    /// <summary>
    /// Every path of a save slot starts here. This is how the game finds the friend's snapshot. It is installed when the main
    /// menu opens: touching SaveSystem before the game has set up its folders breaks that class, and the game loads forever.
    /// </summary>
    [HarmonyPatch(typeof(SaveSystem), "SaveLocationForSlot")]
    internal static class SlotFolderPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ref string __result)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                __result = VisitGuard.Folder;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(SlotFolderPatch), exception);
            }

            return false;
        }
    }
}
