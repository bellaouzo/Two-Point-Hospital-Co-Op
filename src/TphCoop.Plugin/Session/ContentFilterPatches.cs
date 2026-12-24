using System;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Where the game asks what is available. Every patch that changes an answer turns a yes into a no, never the other way
/// round. Outside a session they do nothing.
/// </summary>
internal static class ContentFilterPatches
{
    public static readonly Type[] All =
    {
        typeof(InstalledPatch),
        typeof(OwnedPatch),
        typeof(PrimePatch),
        typeof(OffersPatch),
        typeof(OutfitPatch),
        typeof(ResearchPatch),
    };

    /// <summary>The number 0 stands for the base game.</summary>
    private static bool Hides(GameID content) => ContentFilter.IsActive && content.AsUint() != 0;

    [HarmonyPatch(typeof(OSManager), nameof(OSManager.IsDlcInstalled))]
    internal static class InstalledPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameID appID, ref bool __result)
        {
            try
            {
                __result &= !Hides(appID);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(InstalledPatch), exception);
            }
        }
    }

    [HarmonyPatch(typeof(OSManager), nameof(OSManager.IsDlcOwned))]
    internal static class OwnedPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameID appID, ref bool __result)
        {
            try
            {
                __result &= !Hides(appID);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(OwnedPatch), exception);
            }
        }
    }

    [HarmonyPatch(typeof(UserProfile), nameof(UserProfile.PrimeEntitlementClaimed))]
    internal static class PrimePatch
    {
        [HarmonyPostfix]
        private static void Postfix(ref bool __result)
        {
            try
            {
                __result &= !ContentFilter.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PrimePatch), exception);
            }
        }
    }

    /// <summary>Without this, the career map offers hidden hospitals for sale, even to players who own them.</summary>
    [HarmonyPatch(typeof(PlatformFeatureSupport), nameof(PlatformFeatureSupport.IsFeatureSupported))]
    internal static class OffersPatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlatformFeatureSupport.FeatureType feature, ref bool __result)
        {
            try
            {
                __result &= !(ContentFilter.IsActive && feature == PlatformFeatureSupport.FeatureType.DLCPurchase);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(OffersPatch), exception);
            }
        }
    }

    /// <summary>
    /// Loading a hospital replaces outfits of missing DLC for good. The host's staff keep what they wear, and the hospital is
    /// not shared then. A guest does not need this, because their copy is never saved.
    /// </summary>
    [HarmonyPatch(typeof(Staff), nameof(Staff.RestoreFromSave))]
    internal static class OutfitPatch
    {
        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                ContentFilter.IsSuspended = !VisitGuard.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(OutfitPatch), exception);
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer()
        {
            try
            {
                ContentFilter.IsSuspended = false;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(OutfitPatch), exception);
            }
        }
    }

    /// <summary>
    /// This removes research from the career when its reward belongs to missing DLC, with all progress. It also tidies up
    /// finished research, and that can wait until the career is opened without co-op.
    /// </summary>
    [HarmonyPatch(typeof(Metagame), nameof(Metagame.RemoveExcludedResearchProjects))]
    internal static class ResearchPatch
    {
        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                return !ContentFilter.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(ResearchPatch), exception);
                return true;
            }
        }
    }
}
