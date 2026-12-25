using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using TH20;
using TphCoop.Core;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Patching;
using TphCoop.Plugin.People;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin.Mirror;

/// <summary>
/// Turns the hospital of a guest into a picture of the host's: cameras, menus, sounds and effects run, and everything that
/// decides something stands still. The table in docs/ARCHITECTURE.md has the reasons.
/// </summary>
internal static class MirrorPatches
{
    public static readonly Type[] All =
    {
        typeof(HostOnlyPatch),
        typeof(ComponentsPatch),
        typeof(ComponentsLatePatch),
        typeof(PeoplePatch),
        typeof(WalkingPatch),
        typeof(AdvisorPatch),
        typeof(AnimationEventPatch),
        typeof(BalancePatch),
        typeof(CalendarPatch),
    };

    private static bool s_isInstalled;

    /// <summary>
    /// There are many of them, and they take half a second, so only a player who visits somebody waits for them. Afterwards
    /// they stay and do nothing outside a visit.
    /// </summary>
    /// <exception cref="InvalidOperationException">The visit must not start.</exception>
    public static void Install()
    {
        if (s_isInstalled)
        {
            return;
        }

        // With a name of their own, because a failure takes back everything under the same name.
        var watch = Stopwatch.StartNew();
        var problems = PatchInstaller.Apply(new Harmony($"{ModInfo.Id}.mirror"), All);
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", problems));
        }

        s_isInstalled = true;
        PluginLog.For("Mirror").LogDebug($"Installed in {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>What only the host does.</summary>
    [HarmonyPatch]
    internal static class HostOnlyPatch
    {
        [HarmonyTargetMethods]
        private static IEnumerable<MethodBase> Targets() => HostOnly.FindMethods();

        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                return !VisitGuard.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(HostOnlyPatch), exception);
                return false;
            }
        }
    }

    /// <summary>The parts of rooms, items and people.</summary>
    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.Tick))]
    internal static class ComponentsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<Entity> ____tickEntities, List<Entity> ____tickEntitiesDontSave)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                MirrorComponents.Tick(____tickEntities);
                MirrorComponents.Tick(____tickEntitiesDontSave);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(ComponentsPatch), exception);
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.LateTick))]
    internal static class ComponentsLatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<Entity> ____tickEntities, List<Entity> ____tickEntitiesDontSave)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                // Before the parts, because the change from one animation to another starts from where a person is.
                PeopleSync.Current?.Place();
                MirrorComponents.LateTick(____tickEntities);
                MirrorComponents.LateTick(____tickEntitiesDontSave);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(ComponentsLatePatch), exception);
            }

            return false;
        }
    }

    /// <summary>Arrivals, departures and everything a person does by themselves.</summary>
    [HarmonyPatch(typeof(CharacterManager), nameof(CharacterManager.Update))]
    internal static class PeoplePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(CharacterManager __instance, Level ____level)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                PeopleSync.Current?.Play(____level);
                MirrorPeople.Update(__instance.AllCharacters);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PeoplePatch), exception);
            }

            return false;
        }
    }

    /// <summary>Unity moves a walking person without asking the game, so stopping the game's code is not enough.</summary>
    [HarmonyPatch(typeof(NavPath), nameof(NavPath.RestoreFromSave))]
    internal static class WalkingPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NavPath __instance, Character ____character)
        {
            try
            {
                if (VisitGuard.IsActive)
                {
                    MirrorPeople.Hold(__instance, ____character);
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(WalkingPatch), exception);
            }
        }
    }

    /// <summary>The adviser still says what is waiting, but does not look for something to say.</summary>
    [HarmonyPatch(typeof(Advisor), nameof(Advisor.Update))]
    internal static class AdvisorPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<AdvisorMessageDefinition> ____urgentMessageList)
        {
            try
            {
                return !VisitGuard.IsActive || ____urgentMessageList.Count > 0;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AdvisorPatch), exception);
                return false;
            }
        }
    }

    /// <summary>Animations also drop litter, change needs and take money at the right moment. On a guest they only look right.</summary>
    [HarmonyPatch(typeof(AnimationEventListener), nameof(AnimationEventListener.Event))]
    internal static class AnimationEventPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(AnimationEvent animationEvent)
        {
            try
            {
                return !VisitGuard.IsActive || !MirrorPeople.IsSimulation(animationEvent.stringParameter);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AnimationEventPatch), exception);
                return false;
            }
        }
    }

    /// <summary>
    /// A guest's calendar goes to where the host's is. The game still counts the days itself, so the menus hear about each one.
    /// </summary>
    [HarmonyPatch(typeof(TimelineManager), nameof(TimelineManager.Update))]
    internal static class CalendarPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ref float deltaTime, ref float ____elapsedTime, int ____totalGameDaysPassed)
        {
            try
            {
                if (VisitGuard.IsActive)
                {
                    deltaTime = 0;
                    if (HospitalClock.Current?.FindDate() is { } date && date.Day >= ____totalGameDaysPassed)
                    {
                        ____elapsedTime = 0;
                        deltaTime = ((date.Day - ____totalGameDaysPassed) * GameAlgorithms.Config.SecondsPerDay) + date.TimeOfDay;
                    }
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(CalendarPatch), exception);
            }
        }
    }

    /// <summary>
    /// All money goes through here. A guest sees the amount rise from the room or item, and the balance itself comes from the host.
    /// </summary>
    [HarmonyPatch(typeof(FinanceManager), "ModifyBalance")]
    internal static class BalancePatch
    {
        private static readonly Type s_change = AccessTools.Inner(typeof(FinanceManager), "ModifyBalanceParams");
        private static readonly FieldInfo s_amount = AccessTools.Field(s_change, "Amount");
        private static readonly FieldInfo s_place = AccessTools.Field(s_change, "InWorldMessagePosition");

        [HarmonyPrefix]
        private static bool Prefix(object modifyParams, Level ____level)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                var amount = (int)s_amount.GetValue(modifyParams);
                if (amount != 0 && s_place.GetValue(modifyParams) is Vector3 place)
                {
                    ____level.InWorldMessages?.ShowMessage(
                        StringUtils.FormatCurrency(amount), place, 2, amount > 0 ? InWorldMessages.MessageType.Income : InWorldMessages.MessageType.Cost);
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(BalancePatch), exception);
            }

            return false;
        }
    }
}
